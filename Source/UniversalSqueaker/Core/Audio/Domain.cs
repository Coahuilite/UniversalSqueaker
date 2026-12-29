using System;
using System.Collections.Generic;

namespace UniversalSqueaker.Kernel;

// 域键：AudioDomain(Race, Xenotype?) 取代旧 scope+targetDefName 字符串域键。
// 零游戏运行时引用；PoolKey 序数排序保证跨重建稳定（orphan 语义沿用）。
// AudioDomain 是池字典键，按域值比较。

public readonly struct RaceKey : IEquatable<RaceKey>
{
    public readonly string DefName;

    public RaceKey(string defName) => DefName = defName;

    public static bool IsValid(string? defName) => !string.IsNullOrWhiteSpace(defName);

    public bool Equals(RaceKey other) => string.Equals(DefName, other.DefName, StringComparison.Ordinal);
    public override bool Equals(object? obj) => obj is RaceKey other && Equals(other);
    public override int GetHashCode() => DefName == null ? 0 : StringComparer.Ordinal.GetHashCode(DefName);
    public static bool operator ==(RaceKey a, RaceKey b) => a.Equals(b);
    public static bool operator !=(RaceKey a, RaceKey b) => !a.Equals(b);
    public override string ToString() => DefName ?? "";
}

public readonly struct XenotypeKey : IEquatable<XenotypeKey>
{
    public readonly string DefName;

    public XenotypeKey(string defName) => DefName = defName;

    public bool Equals(XenotypeKey other) => string.Equals(DefName, other.DefName, StringComparison.Ordinal);
    public override bool Equals(object? obj) => obj is XenotypeKey other && Equals(other);
    public override int GetHashCode() => DefName == null ? 0 : StringComparer.Ordinal.GetHashCode(DefName);
    public static bool operator ==(XenotypeKey a, XenotypeKey b) => a.Equals(b);
    public static bool operator !=(XenotypeKey a, XenotypeKey b) => !a.Equals(b);
    public override string ToString() => DefName ?? "";
}

// NonPawn is the legacy namespaced author protocol. It must never alias a loaded Def.
public enum AudioDomainFamily { Pawn, NonPawn, Thing, WorldObject }

public readonly struct AudioDomain : IEquatable<AudioDomain>
{
    public readonly RaceKey Race;
    public readonly XenotypeKey? Xenotype;
    public readonly AudioDomainFamily Family;
    public readonly string? ObjectNamespace;
    public readonly string? ObjectTarget;
    public bool IsNonPawn => Family != AudioDomainFamily.Pawn;

    public AudioDomain(RaceKey race, XenotypeKey? xenotype)
    {
        Race = race;
        Xenotype = xenotype;
        Family = AudioDomainFamily.Pawn;
        ObjectNamespace = null;
        ObjectTarget = null;
    }

    private AudioDomain(string objectNamespace, string target)
    {
        if (!HasLegacyNonPawnForm(objectNamespace, target))
        {
            throw new ArgumentException("NonPawn requires a namespace and exact target");
        }
        Family = AudioDomainFamily.NonPawn;
        ObjectNamespace = objectNamespace;
        ObjectTarget = target;
        Race = default;
        Xenotype = null;
    }

    public static AudioDomain NonPawn(string objectNamespace, string target) => new(objectNamespace, target);

    private AudioDomain(AudioDomainFamily root, string defName)
    {
        Family = root;
        Race = default;
        Xenotype = null;
        ObjectNamespace = null;
        ObjectTarget = SubjectDomain.CheckAuthoringComponent(defName, nameof(defName), false);
    }

    internal static AudioDomain NativeObject(string root, string defName) => root switch
    {
        "Thing" => new AudioDomain(AudioDomainFamily.Thing, defName),
        "WorldObject" => new AudioDomain(AudioDomainFamily.WorldObject, defName),
        _ => throw new ArgumentException("Unknown object root", nameof(root))
    };

    internal string Host => Family switch
    {
        AudioDomainFamily.Pawn => "Pawn",
        AudioDomainFamily.NonPawn => "NonPawn",
        AudioDomainFamily.Thing => "Thing",
        AudioDomainFamily.WorldObject => "WorldObject",
        _ => throw new InvalidOperationException("Unknown audio domain")
    };

    /// <summary>The ONE construction site of a legacy Pawn-family key: the target axis is the race
    /// defName and the child axis is the xenotype defName, taken separately and never derived from each
    /// other. A null child means "no xenotype dimension"; an EMPTY-string child is the historical raw
    /// key shape and must stay a distinct child (it keeps exact ≠ target root). Shared by
    /// <see cref="SubjectDomain.ToAudioDomain"/>, <see cref="SubjectDomain.TryToAudioDomain"/> and
    /// <see cref="AudioDomains.TryFromRaceKeys"/>, so no caller restates the pair.</summary>
    internal static AudioDomain LegacyRaceForm(string raceDefName, string? xenotypeDefName)
        => new(new RaceKey(raceDefName), xenotypeDefName == null ? null : new XenotypeKey(xenotypeDefName));

    /// <summary>ONE origin of the historical NonPawn component rule (namespace and exact target are
    /// both non-blank and already trimmed). The private constructor above, the NonPawn parser below and
    /// <see cref="SubjectDomain.TryToAudioDomain"/> all read this predicate, so the unified bridge never
    /// restates a second rule and can never disagree with the key it claims to represent. It is a
    /// FORM check only: it grants no admission, source or eligibility.</summary>
    internal static bool HasLegacyNonPawnForm(string objectNamespace, string target)
        => !string.IsNullOrWhiteSpace(objectNamespace) && objectNamespace == objectNamespace.Trim()
            && !string.IsNullOrWhiteSpace(target) && target == target.Trim();

    /// <summary>显式目标根（UNIFIED §3.1 替代歧义 Parent 语义）：音频常规后备、末级内置表与
    /// 能力查表的锚点。NonPawn 与 race-only 恒等自身（常规层对该池只访问一次），带 xeno 的
    /// Pawn 收敛到 race-only。旧 Pawn/NonPawn 序列化与本类型公共入口保持不变。</summary>
    public AudioDomain TargetRoot => IsNonPawn ? this : new AudioDomain(Race, null);

    /// <summary>旧公开入口：保留为 <see cref="TargetRoot"/> 的别名（tools 锚点不变）；新代码用 TargetRoot。</summary>
    public AudioDomain Parent => TargetRoot;

    /// <summary>统一类别域身份只读投影（配置分类身份，不替代采集事实的实例 token）。
    /// 与 <see cref="SubjectDomain.ToAudioDomain"/> 对全部旧合法键无损往返。</summary>
    public SubjectDomain Subject => SubjectDomain.FromAudioDomain(this);

    // Legacy object domains cannot have children. Do not construct their tagged host string
    // on every sound selection or sustain check just to establish that fact.
    internal bool HasSeparateTargetRoot
    {
        get
        {
            if (IsNonPawn) return false;
            var exact = Subject;
            return exact.TryTargetRoot(out var root) && root != exact;
        }
    }

    internal string ResponseTarget => ObjectTarget ?? Race.DefName;
    public bool IsRaceOnly => Family == AudioDomainFamily.Pawn && Xenotype == null;

#if !US_DISCOVERY_CONTRACT && !US_OFFICIAL
    // Compatibility projection for request fields and the historical tier labels. A supplied
    // sound's SourceDomain is independent of the exact subject these fields describe.
    internal Responses.SubjectFamily ResponseFamily => Family switch
    {
        AudioDomainFamily.Thing => Responses.SubjectFamily.Thing,
        AudioDomainFamily.WorldObject => Responses.SubjectFamily.WorldObject,
        AudioDomainFamily.NonPawn => Responses.SubjectFamily.NonPawn,
        _ => Responses.SubjectFamily.PawnRace
    };
    internal ChainTier RootPackTier => IsNonPawn ? ChainTier.ObjectPack : ChainTier.RacePack;
    internal bool MatchesResponse(Responses.SubjectFamily family, string targetNamespace, string target, string child)
        => ResponseFamily == family && (ObjectNamespace ?? "") == targetNamespace && ResponseTarget == target
            && (Xenotype?.DefName ?? "") == child;
#endif

    public bool Equals(AudioDomain other)
        => Family == other.Family && Race.Equals(other.Race) && Xenotype.Equals(other.Xenotype)
            && ObjectNamespace == other.ObjectNamespace && ObjectTarget == other.ObjectTarget;
    public override bool Equals(object? obj) => obj is AudioDomain other && Equals(other);
    public override int GetHashCode()
    {
        unchecked
        {
            return (Race.GetHashCode() * 397) ^ (Xenotype?.GetHashCode() ?? 0) ^ (ObjectNamespace?.GetHashCode() ?? 0) ^ (ObjectTarget?.GetHashCode() ?? 0) ^ (int)Family;
        }
    }
    public static bool operator ==(AudioDomain a, AudioDomain b) => a.Equals(b);
    public static bool operator !=(AudioDomain a, AudioDomain b) => !a.Equals(b);

    // 旧序列化字节（race[+xeno] / "NonPawn:<escaped>"）刻意逐字保留（既有池键、entryKey 与 tools 锚点）；
    // 统一有界无歧义编码并行存在于 SubjectDomain.CanonicalKey，持久化切换归后续窗口裁定。
    // 代理项边界的评估结论（PR #2 r2）：本方法只走 BCL 的 Uri.EscapeDataString，不承担也不声明代理项
    // 单射——既有字节面是池键/entryKey/tools 锚点的 ABI，改动它的转义语义才是回归（本批未改）。
    // WTF-8 形（孤立代理项编码成三字节、与真实 U+FFFD 不同码）只存在于 SubjectDomain 的桥接键编码器，
    // 作用域限于旧 C# 可构造的原始分量；作者新键在 CheckAuthoringComponent 已拒孤立代理项，常规供音的
    // 目标根判断（AudioDomain.HasSeparateTargetRoot → SubjectDomain.TryTargetRoot）不调用任何编码器。
    public override string ToString()
    {
        if (Family is AudioDomainFamily.Thing or AudioDomainFamily.WorldObject)
            return Subject.CanonicalKey;
        if (IsNonPawn)
        {
            return "NonPawn:" + Uri.EscapeDataString(ObjectNamespace!) + "/" + Uri.EscapeDataString(ObjectTarget!);
        }
        return Xenotype == null ? Race.DefName : Race.DefName + "+" + Xenotype.Value.DefName;
    }
}

#if !US_DISCOVERY_CONTRACT
[Obsolete("Deprecated in 0.8.x; scheduled for removal in 0.9.x.")]
public enum AudioDomainStatus { Available, Dormant, TargetUnavailable, Orphan }

/// <summary>域状态分类：装配+选择存在=Available；
/// 未装配但选择存在=TargetUnavailable；装配但无选择=Orphan（域感知后由适配层调用）。</summary>
[Obsolete("Deprecated in 0.8.x; scheduled for removal in 0.9.x.")]
public static class AudioDomainStatuses
{
    public static AudioDomainStatus Classify(AudioDomain domain, bool assembled, bool selectionExists, bool biotechActive)
    {
        if (!biotechActive && domain.Xenotype != null) return AudioDomainStatus.Dormant;
        if (!assembled) return selectionExists ? AudioDomainStatus.TargetUnavailable : AudioDomainStatus.Orphan;
        return selectionExists ? AudioDomainStatus.Available : AudioDomainStatus.Orphan;
    }
}

/// <summary>域键工具：构造/校验/去重/排序 <see cref="AudioDomain"/>。只处理键，不判断音频归属。</summary>
public static class AudioDomains
{
    /// <summary>DecisionInput uses an empty child field for “no xenotype”. Keep that convention at
    /// this boundary; the raw SubjectDomain bridge separately preserves a present, empty child.</summary>
    internal static bool TryFromRaceKeys(string? raceDefName, string? xenotypeDefName, out AudioDomain domain)
    {
        domain = default;
        if (!RaceKey.IsValid(raceDefName)) return false;
        domain = AudioDomain.LegacyRaceForm(raceDefName!, xenotypeDefName == "" ? null : xenotypeDefName);
        return true;
    }

    /// <summary>Non-throwing legacy object-domain key. False for a namespace or target the historical
    /// <see cref="AudioDomain.NonPawn"/> constructor rejects (blank or untrimmed) — the same predicate,
    /// so this never accepts a key the parser or the unified bridge would later refuse.</summary>
    internal static bool TryFromObjectForm(string? objectNamespace, string? objectTarget, out AudioDomain domain)
    {
        domain = default;
        if (objectNamespace == null || objectTarget == null
            || !AudioDomain.HasLegacyNonPawnForm(objectNamespace, objectTarget)) return false;
        domain = AudioDomain.NonPawn(objectNamespace, objectTarget);
        return true;
    }

    public static bool TryCreate(string? raceDefName, string? xenotypeDefName, out AudioDomain domain)
    {
        domain = default;
        if (string.IsNullOrWhiteSpace(raceDefName)) return false;
        RaceKey race = new(raceDefName!);
        // 空字符串继续视为“无 xeno”（race-only）；纯空白 xeno 是非法 defName，拒绝。
        if (string.IsNullOrEmpty(xenotypeDefName))
        {
            domain = new AudioDomain(race, null);
            return true;
        }
        if (string.IsNullOrWhiteSpace(xenotypeDefName)) return false;
        domain = new AudioDomain(race, new XenotypeKey(xenotypeDefName!));
        return true;
    }

    public static AudioDomain RaceOnly(string raceDefName)
    {
        if (string.IsNullOrWhiteSpace(raceDefName))
            throw new ArgumentException("Race defName must not be null or whitespace.", nameof(raceDefName));
        return new AudioDomain(new RaceKey(raceDefName), null);
    }

    public static bool TryParseNonPawn(string value, out AudioDomain domain)
    {
        domain = default;
        const string prefix = "NonPawn:";
        if (value == null || !value.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }
        int separator = value.IndexOf('/', prefix.Length);
        if (separator < 0)
        {
            return false;
        }
        string scope = Uri.UnescapeDataString(value.Substring(prefix.Length, separator - prefix.Length));
        string target = Uri.UnescapeDataString(value.Substring(separator + 1));
        if (!AudioDomain.HasLegacyNonPawnForm(scope, target))
        {
            return false;
        }
        domain = AudioDomain.NonPawn(scope, target);
        return domain.ToString() == value;
    }

    public static IReadOnlyList<AudioDomain> CollectDomains(IEnumerable<AudioDomain> domains)
    {
        var result = new List<AudioDomain>(new HashSet<AudioDomain>(domains));
        result.Sort(Compare);
        return result;
    }

    public static int Compare(AudioDomain left, AudioDomain right)
    {
        int family = left.Family.CompareTo(right.Family);
        if (family != 0)
        {
            return family;
        }
        if (left.IsNonPawn)
        {
            int scope = StringComparer.Ordinal.Compare(left.ObjectNamespace, right.ObjectNamespace);
            return scope != 0 ? scope : StringComparer.Ordinal.Compare(left.ObjectTarget, right.ObjectTarget);
        }
        int race = StringComparer.Ordinal.Compare(left.Race.DefName, right.Race.DefName);
        return race != 0 ? race : StringComparer.Ordinal.Compare(left.Xenotype?.DefName, right.Xenotype?.DefName);
    }

    public static IReadOnlyList<AudioDomain> Collect(IEnumerable<(string race, string? xeno)> sources)
    {
        List<AudioDomain> result = new();
        HashSet<AudioDomain> seen = new();
        foreach ((string race, string? xeno) in sources ?? Array.Empty<(string, string?)>())
        {
            if (!TryCreate(race, xeno, out AudioDomain domain)) continue;
            if (seen.Add(domain)) result.Add(domain);
        }
        result.Sort(static (a, b) =>
        {
            int byRace = StringComparer.Ordinal.Compare(a.Race.DefName, b.Race.DefName);
            if (byRace != 0) return byRace;
            string aXeno = a.Xenotype?.DefName ?? "";
            string bXeno = b.Xenotype?.DefName ?? "";
            return StringComparer.Ordinal.Compare(aXeno, bXeno);
        });
        return result;
    }
}
#endif
