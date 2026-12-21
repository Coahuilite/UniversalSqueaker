using System;
using System.Collections.Generic;

namespace UniversalSqueaker.Kernel;

/// <summary>一个域的池：条目按 PackKey 序数排序（跨重建稳定，orphan 语义沿用旧 GetSelected 的 Sort）。</summary>
public sealed class DomainPool
{
    public readonly AudioDomain Domain;
    public readonly IReadOnlyList<VoicePackEntry> Entries;

    internal DomainPool(AudioDomain domain, List<VoicePackEntry> entries)
    {
        Domain = domain;
        var copy = new List<VoicePackEntry>(entries);
        copy.Sort((a, b) => StringComparer.Ordinal.Compare(a.PackKey, b.PackKey));
        Entries = copy.AsReadOnly();
    }
}

/// <summary>
/// 不可变选择注册表。语义规范（锚定历史等价评审）：
///   Off       → 仅内置表
///   Fallback  → XenotypePack → RacePack → PackFallback → BuiltInFallback 四级短路
///   Remix     → 四级（非 None）等权折叠，固定序 [xeno, race, pack fallback, builtin]
///   entry 级过滤 = 年龄变体候选集 → egg 资格 → gate；variant 级带权 = ActionSoundSet.Weight 累计权重；
///   sound 级过滤 = 旧 pack.Choose 内过滤；等权抽取 = floor(rolls.Next01() * N) 的分布等价。
///   带权 = entry.Weight 累计权重 + ActionSoundSet.Weight 累计权重；ageTag 未声明、egg 关闭、无 PackFallback 时严格保留 0.3.0 行为。
/// </summary>
public sealed class SqueakPoolRegistry
{
    private readonly IReadOnlyDictionary<AudioDomain, DomainPool> poolsByDomain;
    private readonly IRootAudioSource builtIn;
    internal bool HasFinalSource => builtIn is not RootAudioIndex { IsEmpty: true };

    public static SqueakPoolRegistry Empty => new(Array.Empty<VoicePackEntry>(), RootAudioIndex.Empty);

    public SqueakPoolRegistry(IReadOnlyList<VoicePackEntry> entries, IRootAudioSource builtIn)
    {
        this.builtIn = builtIn ?? throw new ArgumentNullException(nameof(builtIn));
        Dictionary<AudioDomain, List<VoicePackEntry>> grouped = new();
        foreach (VoicePackEntry entry in entries ?? Array.Empty<VoicePackEntry>())
        {
            if (entry == null || entry.PackKey == null || entry.Actions == null) continue;
            if (!IsPositiveFinite(entry.Weight)) continue;
            if (!grouped.TryGetValue(entry.Domain, out List<VoicePackEntry>? list))
            {
                list = new List<VoicePackEntry>();
                grouped.Add(entry.Domain, list);
            }
            list.Add(entry);
        }
        Dictionary<AudioDomain, DomainPool> pools = new();
        foreach (KeyValuePair<AudioDomain, List<VoicePackEntry>> group in grouped) pools.Add(group.Key, new DomainPool(group.Key, group.Value));
        poolsByDomain = pools;
    }

    /// <summary>选择链求值。<see cref="SelectionMode"/> 是内核 API，适配层负责从设置枚举映射。
    /// 空/空白 ActionKey 与未知 SelectionMode 均显式返回 None，绝不落入 Remix 或字典异常路径。</summary>
    public ChainResult Select(SelectionContext ctx, SelectionMode mode, ISoundGate gate, IRollSource rolls, Func<AudioDomain, string, bool>? selectedPacks = null)
        => Select(ctx, mode, AudioPass.ByMode, gate, rolls, selectedPacks);

    internal ChainResult Select(SelectionContext ctx, SelectionMode mode, AudioPass pass,
        ISoundGate gate, IRollSource rolls, Func<AudioDomain, string, bool>? selectedPacks)
    {
        if (gate == null) throw new ArgumentNullException(nameof(gate));
        if (rolls == null) throw new ArgumentNullException(nameof(rolls));
        return Evaluate(ctx, mode, pass, gate, selectedPacks, rolls, null, out _);
    }

    internal AudioSupply Supply(SelectionContext ctx, SelectionMode mode, AudioPass pass, ISoundGate? gate,
        Func<AudioDomain, string, bool>? selectedPacks)
    {
        Evaluate(ctx, mode, pass, gate, selectedPacks, null, null, out var supply);
        return supply;
    }

    internal bool Authorizes(Responses.AudioCandidate active, SelectionContext ctx, SelectionMode mode,
        ISoundGate? gate, Func<AudioDomain, string, bool>? selectedPacks)
    {
        if (active.Action != ctx.ActionKey ||
            !ctx.Domain.MatchesResponse(active.Family, active.TargetNamespace, active.Domain, active.ChildDomain))
            return false;

        Evaluate(ctx, mode, AudioPass.ByMode, gate, selectedPacks, null, active, out var supply);
        return supply == AudioSupply.Playable;
    }

    // A read without rolls only checks availability. For an active sound, restrict every tier
    // to its original source. A newly available higher tier cannot displace or renew that sound.
    private ChainResult Evaluate(SelectionContext ctx, SelectionMode mode, AudioPass pass, ISoundGate? gate,
        Func<AudioDomain, string, bool>? selectedPacks, IRollSource? rolls,
        Responses.AudioCandidate? active, out AudioSupply supply)
    {
        supply = AudioSupply.None;
        if (string.IsNullOrWhiteSpace(ctx.ActionKey) ||
            mode is not (SelectionMode.Off or SelectionMode.Fallback or SelectionMode.Remix)) return ChainResult.None;

        var exact = ctx.Domain;
        var root = exact.TargetRoot;
        var query = new SupplyQuery(ctx, gate, selectedPacks, active);
        ChainResult vanilla = ChainResult.None;
        if (pass != AudioPass.PacksOnly && query.Allows(root, ChainTier.BuiltInFallback) && (active == null || active.PackKey == "")
            && builtIn.TryGetRootSound(root, ctx.ActionKey, out var sound))
        {
            supply = AudioSupply.Unavailable;
            if ((active == null || active.EntryKey == FinalKey(root, ctx.ActionKey)) && query.Playable(sound))
            {
                supply = AudioSupply.Playable;
                if (rolls == null) return ChainResult.None;
                vanilla = new ChainResult(sound, ChainTier.BuiltInFallback, null, false, query.Source(root),
                    entryKey: FinalKey(root, ctx.ActionKey));
            }
        }
        if (mode == SelectionMode.Off || pass == AudioPass.FinalOnly) return vanilla;

        ChainResult x = exact.HasSeparateTargetRoot
            ? EvaluateTier(PoolFor(exact), ChainTier.XenotypePack, query, rolls, ref supply)
            : ChainResult.None;
        if (rolls == null && supply == AudioSupply.Playable) return ChainResult.None;
        // Preserve the established draw order even when the exact layer wins Fallback.
        var r = EvaluateTier(PoolFor(root), root.RootPackTier, query, rolls, ref supply);
        if (rolls == null && supply == AudioSupply.Playable) return ChainResult.None;
        if (mode == SelectionMode.Fallback && (!x.IsNone || !r.IsNone)) return !x.IsNone ? x : r;

        var p = EvaluateTier(PoolFor(exact), ChainTier.PackFallback, query, rolls, ref supply);
        if (rolls == null) return ChainResult.None;
        return mode == SelectionMode.Fallback
            ? (!p.IsNone ? p : vanilla)
            : SelectRemixFour(x, r, p, vanilla, rolls);
    }

    private static string FinalKey(AudioDomain root, string action) => "final/" + root + "/" + action;

    private readonly struct SupplyQuery
    {
        internal readonly SelectionContext Context;
        internal readonly Responses.AudioCandidate? Active;
        private readonly ISoundGate? gate;
        private readonly Func<AudioDomain, string, bool>? selectedPacks;

        internal SupplyQuery(SelectionContext context, ISoundGate? gate, Func<AudioDomain, string, bool>? selectedPacks,
            Responses.AudioCandidate? active)
        {
            Context = context;
            Active = active;
            this.gate = gate;
            this.selectedPacks = selectedPacks;
        }

        internal SelectionContext Source(AudioDomain source)
            => new(source, Context.ActionKey, Context.Age, Context.Production, Context.AllowEggs, Context.Sustained);

        internal bool Allows(AudioDomain domain, ChainTier tier)
            => Active == null || Active.SourceDomain == domain && (!Active.SourceTier.HasValue || Active.SourceTier == tier);

        internal bool Selected(VoicePackEntry pack)
            => (Active == null || pack.PackKey == (Active.PackKey.Length == 0 ? Active.EntryKey : Active.PackKey))
                && (selectedPacks?.Invoke(pack.Domain, pack.PackKey) ?? true);

        internal bool Playable(string? key)
            => !string.IsNullOrEmpty(key) && (Active == null || key == Active.AudioId)
                && (gate?.Playable(key!, Context) ?? true);

        internal bool HasPlayableKey(ActionSoundSet set)
        {
            foreach (var id in set.SoundKeys)
                if (Playable(id)) return true;
            return false;
        }
    }

    private static ChainResult SelectRemixFour(ChainResult x, ChainResult r, ChainResult p, ChainResult vanilla, IRollSource rolls)
    {
        ChainResult tier0 = x, tier1 = r, tier2 = p, tier3 = vanilla;
        int count = 0;
        if (!tier0.IsNone) count++;
        if (!tier1.IsNone) count++;
        if (!tier2.IsNone) count++;
        if (!tier3.IsNone) count++;
        if (count == 0) return ChainResult.None;
        if (count == 1)
        {
            if (!tier0.IsNone) return tier0;
            if (!tier1.IsNone) return tier1;
            return !tier2.IsNone ? tier2 : tier3;
        }
        int index = RollIndex(count, rolls, SelectionRollPurpose.Tier);
        if (!tier0.IsNone && index-- == 0) return tier0;
        if (!tier1.IsNone && index-- == 0) return tier1;
        if (!tier2.IsNone && index-- == 0) return tier2;
        return tier3;
    }

    public DomainPool? PoolFor(AudioDomain domain) => poolsByDomain.TryGetValue(domain, out DomainPool? pool) ? pool : null;

    /// <summary>诊断/编辑器枚举。</summary>
    public IReadOnlyList<DomainPool> PoolsFor(AudioDomain domain)
    {
        DomainPool? pool = PoolFor(domain);
        return pool == null ? Array.Empty<DomainPool>() : new[] { pool };
    }

    private static int VariantIndex(IReadOnlyList<ActionSoundSet> sets, ActionSoundSet selected)
    {
        for (int i = 0; i < sets.Count; i++) if (ReferenceEquals(sets[i], selected)) return i;
        throw new InvalidOperationException("Selected variant was not in its declared action");
    }

    private static string VariantKey(VoicePackEntry pack, string action, ActionSoundSet variant)
        => variant.Entry?.EntryKey ?? pack.PackKey + "/" + action + "/variant/" + VariantIndex(pack.Actions[action], variant);

    private static ChainResult EvaluateTier(DomainPool? pool, ChainTier tier, SupplyQuery query,
        IRollSource? rolls, ref AudioSupply supply)
    {
        if (pool == null || !query.Allows(pool.Domain, tier)) return ChainResult.None;
        bool fallback = tier == ChainTier.PackFallback;
        var ctx = query.Context;
        var active = query.Active;
        List<VoicePackEntry>? valid = null;
        Dictionary<VoicePackEntry, List<ActionSoundSet>>? selectedVariants = null;
        foreach (var pack in pool.Entries)
        {
            if (!query.Selected(pack)) continue;
            if (fallback)
            {
                if (pack.PackFallback == null || !pack.PackFallback.TryGetValue(ctx.ActionKey, out var key)) continue;
                if (active != null && active.EntryKey != pack.FallbackKey(ctx.ActionKey)) continue;
                if (supply == AudioSupply.None) supply = AudioSupply.Unavailable;
                if (!query.Playable(key)) continue;
            }
            else
            {
                if (!pack.TryGetAction(ctx.ActionKey, out var variants)) continue;
                AgeBucket? age = ApplicableAge(variants, ctx);
                List<ActionSoundSet>? available = null;
                foreach (var set in variants)
                {
                    if (set == null || set.AgeTag != age || set.IsEgg && !ctx.AllowEggs) continue;
                    if (active != null && active.EntryKey != VariantKey(pack, ctx.ActionKey, set)) continue;
                    if (supply == AudioSupply.None) supply = AudioSupply.Unavailable;
                    if (!query.HasPlayableKey(set)) continue;
                    if (rolls == null)
                    {
                        supply = AudioSupply.Playable;
                        return ChainResult.None;
                    }
                    (available ??= new()).Add(set);
                }
                if (available == null) continue;
                (selectedVariants ??= new()).Add(pack, available);
            }
            supply = AudioSupply.Playable;
            if (rolls == null) return ChainResult.None;
            (valid ??= new()).Add(pack);
        }
        if (valid == null || rolls == null) return ChainResult.None;
        VoicePackEntry chosen = DrawEntry(valid, rolls);
        var source = query.Source(chosen.Domain);
        if (fallback)
            return new ChainResult(chosen.PackFallback![ctx.ActionKey], tier, chosen.PackKey, false, source,
                entryKey: chosen.FallbackKey(ctx.ActionKey));

        ActionSoundSet chosenSet = DrawVariant(selectedVariants![chosen], rolls);
        string? sound = DrawSoundKey(chosenSet, query, rolls);
        return sound == null ? ChainResult.None : new ChainResult(sound, tier, chosen.PackKey, chosenSet.IsEgg,
            source, chosenSet, VariantKey(chosen, ctx.ActionKey, chosenSet));
    }

    private static AgeBucket? ApplicableAge(IReadOnlyList<ActionSoundSet> variants, SelectionContext ctx)
    {
        // Reserve the exact group before testing eggs and binding, even if every sound is unavailable.
        // The Adult default in an object frame is not an observation about the object or its holder.
        if (ctx.Domain.Family is not (AudioDomainFamily.Thing or AudioDomainFamily.WorldObject))
            foreach (var set in variants)
                if (set != null && set.AgeTag == ctx.Age) return ctx.Age;
        return null;
    }

    /// <summary>变体级带权抽取：ActionSoundSet.Weight 累计权重；非法权重按 1f 等权处理，避免 NaN/0 清空候选。</summary>
    private static ActionSoundSet DrawVariant(List<ActionSoundSet> variants, IRollSource rolls)
    {
        if (variants.Count == 1) return variants[0];
        double total = 0;
        foreach (ActionSoundSet set in variants) total += EffectiveVariantWeight(set.Weight);
        double roll = Roll(rolls, SelectionRollPurpose.Variant) * total;
        double cumulative = 0;
        foreach (ActionSoundSet set in variants)
        {
            cumulative += EffectiveVariantWeight(set.Weight);
            if (roll < cumulative) return set;
        }
        return variants[variants.Count - 1];
    }

    private static double EffectiveVariantWeight(float weight) => IsPositiveFinite(weight) ? weight : 1.0;

    private static VoicePackEntry DrawEntry(List<VoicePackEntry> valid, IRollSource rolls)
    {
        if (valid.Count == 1) return valid[0];
        // 构造期已过滤无效 Weight，此处权重恒为有限正数。
        double total = 0;
        foreach (VoicePackEntry entry in valid) total += entry.Weight;
        double roll = Roll(rolls, SelectionRollPurpose.Pack) * total;
        double cumulative = 0;
        foreach (VoicePackEntry entry in valid)
        {
            cumulative += entry.Weight;
            if (roll < cumulative) return entry;
        }
        return valid[valid.Count - 1];
    }

    private static string? DrawSoundKey(ActionSoundSet set, SupplyQuery query, IRollSource rolls)
    {
        if (set.SoundKeys == null || set.SoundKeys.Count == 0) return null;
        // sound 级过滤（= 旧 pack.Choose 内过滤）：逐个 playable 等权抽取。
        List<string> playable = new(set.SoundKeys.Count);
        foreach (string soundKey in set.SoundKeys)
        {
            if (query.Playable(soundKey)) playable.Add(soundKey);
        }
        if (playable.Count == 0) return null;
        return playable.Count == 1 ? playable[0] : playable[RollIndex(playable.Count, rolls, SelectionRollPurpose.Sound)];
    }

    /// <summary>等权索引：floor(Next01() * count)，clamp 到 count-1。</summary>
    private static int RollIndex(int count, IRollSource rolls, SelectionRollPurpose purpose)
    {
        int index = (int)(Roll(rolls, purpose) * count);
        if (index < 0) index = 0;
        if (index >= count) index = count - 1;
        return index;
    }

    private static double Roll(IRollSource source, SelectionRollPurpose purpose)
        => source is ISelectionRollSource tagged ? tagged.Next01(purpose) : source.Next01();

    private static bool IsPositiveFinite(float value) => value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
}
