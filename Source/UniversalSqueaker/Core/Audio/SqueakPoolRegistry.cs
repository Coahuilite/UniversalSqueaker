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

/// <summary>按精确域索引普通包。可用性预检和持续音复核与抽取共用资格判定。</summary>
public sealed class SqueakPoolRegistry
{
    private readonly IReadOnlyDictionary<AudioDomain, DomainPool> poolsByDomain;

    public static SqueakPoolRegistry Empty => new(Array.Empty<VoicePackEntry>());

    public SqueakPoolRegistry(IReadOnlyList<VoicePackEntry> entries)
    {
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

    public ChainResult Select(SelectionContext ctx, ISoundGate gate, IRollSource rolls,
        Func<AudioDomain, string, bool>? selectedPacks = null)
    {
        if (gate == null) throw new ArgumentNullException(nameof(gate));
        if (rolls == null) throw new ArgumentNullException(nameof(rolls));
        return Evaluate(ctx, gate, selectedPacks, rolls, null, out _);
    }

    internal AudioSupply Supply(SelectionContext ctx, ISoundGate? gate, Func<AudioDomain, string, bool>? selectedPacks)
    {
        Evaluate(ctx, gate, selectedPacks, null, null, out var supply);
        return supply;
    }

    internal bool Authorizes(Responses.AudioCandidate active, SelectionContext ctx,
        ISoundGate? gate, Func<AudioDomain, string, bool>? selectedPacks)
    {
        if (active.Action != ctx.ActionKey ||
            !ctx.Domain.MatchesResponse(active.Family, active.TargetNamespace, active.Domain, active.ChildDomain))
            return false;

        Evaluate(ctx, gate, selectedPacks, null, active, out var supply);
        return supply == AudioSupply.Playable;
    }

    // A read without rolls only checks availability. For an active sound, restrict every tier
    // to its original source. A newly available higher tier cannot displace or renew that sound.
    private ChainResult Evaluate(SelectionContext ctx, ISoundGate? gate,
        Func<AudioDomain, string, bool>? selectedPacks, IRollSource? rolls,
        Responses.AudioCandidate? active, out AudioSupply supply)
    {
        supply = AudioSupply.None;
        if (string.IsNullOrWhiteSpace(ctx.ActionKey)) return ChainResult.None;

        var query = new SupplyQuery(ctx, gate, selectedPacks, active);
        if (ctx.Domain.HasSeparateTargetRoot)
        {
            var exact = EvaluateTier(PoolFor(ctx.Domain), ChainTier.XenotypePack, query, rolls, ref supply);
            if (supply == AudioSupply.Playable) return exact;
        }
        var root = ctx.Domain.TargetRoot;
        return EvaluateTier(PoolFor(root), root.RootPackTier, query, rolls, ref supply);
    }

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
        var ctx = query.Context;
        var active = query.Active;
        List<(VoicePackEntry Pack, List<ActionSoundSet> Variants)>? valid = null;
        foreach (var pack in pool.Entries)
        {
            if (!query.Selected(pack) || !pack.TryGetAction(ctx.ActionKey, out var variants)) continue;
            AgeBucket? age = ApplicableAge(variants, ctx);
            List<ActionSoundSet>? available = null;
            foreach (var set in variants)
            {
                if (set == null || set.AgeTag != age || set.IsEgg && !ctx.AllowEggs) continue;
                if (active != null && active.EntryKey != VariantKey(pack, ctx.ActionKey, set)) continue;
                if (supply == AudioSupply.None) supply = AudioSupply.Unavailable;
                if (!query.HasPlayableKey(set)) continue;
                supply = AudioSupply.Playable;
                if (rolls == null) return ChainResult.None;
                (available ??= new()).Add(set);
            }
            if (available != null) (valid ??= new()).Add((pack, available));
        }
        if (valid == null || rolls == null) return ChainResult.None;
        var (chosen, chosenVariants) = DrawEntry(valid, rolls);
        var source = query.Source(chosen.Domain);
        ActionSoundSet chosenSet = DrawVariant(chosenVariants, rolls);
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

    private static (VoicePackEntry Pack, List<ActionSoundSet> Variants) DrawEntry(
        List<(VoicePackEntry Pack, List<ActionSoundSet> Variants)> valid, IRollSource rolls)
    {
        if (valid.Count == 1) return valid[0];
        // 构造期已过滤无效 Weight，此处权重恒为有限正数。
        double total = 0;
        foreach (var entry in valid) total += entry.Pack.Weight;
        double roll = Roll(rolls, SelectionRollPurpose.Pack) * total;
        double cumulative = 0;
        foreach (var entry in valid)
        {
            cumulative += entry.Pack.Weight;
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
