using System;
using System.Collections.Generic;

namespace UniversalSqueaker.Bootstrap;

/// <summary>Why a declared customer requirement was not admitted into R (§3.2 step 1, §3.1's range
/// sanity). Codes instead of free text: a caller must be able to route on them, and a diagnostic line
/// must not be the only place the reason exists.</summary>
public enum UsRequirementRejectionCode
{
    /// <summary>Nothing was rejected: the value the out-parameter carries on the success path, never
    /// a reason. A caller must test the return value, not this code.</summary>
    None = 0,
    /// <summary>No usable packageId (absent or empty <c>About/About.xml</c> identity).</summary>
    MissingPackageId = 1,
    /// <summary>The epoch element is absent or is not an epoch (§3.1 needs one to bound the range).</summary>
    UnknownApiEpoch = 2,
    /// <summary>A version element that does not parse at all.</summary>
    InvalidVersionSyntax = 3,
    /// <summary>An inverted or empty interval, or an interval that leaves its own epoch - the
    /// <c>apiEpoch = 0.6</c> with <c>[0.6.0, 0.8.0)</c> case §3.1 names explicitly.</summary>
    InvalidRequirementRange = 4,
    /// <summary>Two conflicting requirements for one canonical packageId (§3.2 step 1 "重复 PackageId
    /// 拒判歧义"). The package is then treated as NOT accepted by anything, because its own declared
    /// compatibility cannot be known; see <see cref="UsSelectionResult.AmbiguousRequirementPackageIds"/>.</summary>
    AmbiguousDuplicatePackageId = 5,
    /// <summary>The same canonical packageId declared the same interval more than once. Counted once;
    /// recorded so a caller can see it passed the same package in twice.</summary>
    DuplicateIdenticalRequirement = 6,
}

/// <summary>One customer's declared kernel compatibility demand (§3.2 step 1). Independent of any
/// carrier: a package whose own <c>UsKernel/</c> directory is missing, damaged or absent entirely
/// still contributes its requirement to R, and a carrier can exist without any requirement at all.
/// That separation is what lets §3.2 step 2 keep a damaged standalone carrier's demand in R while
/// eliminating only its offer.</summary>
public readonly struct UsKernelRequirement : IEquatable<UsKernelRequirement>
{
    private UsKernelRequirement(string packageId, UsApiEpoch apiEpoch, UsKernelVersion acceptedMin, UsKernelVersion acceptedMaxExclusive)
    {
        PackageId = packageId;
        ApiEpoch = apiEpoch;
        AcceptedMin = acceptedMin;
        AcceptedMaxExclusive = acceptedMaxExclusive;
    }

    /// <summary>Canonical (trimmed, invariant-lowercase) packageId, the deduplication key of §3.2.</summary>
    public string PackageId { get; }

    public UsApiEpoch ApiEpoch { get; }

    /// <summary>Inclusive lower bound as declared.</summary>
    public UsKernelVersion AcceptedMin { get; }

    /// <summary>Exclusive upper bound as declared.</summary>
    public UsKernelVersion AcceptedMaxExclusive { get; }

    /// <summary>The declared interval, for reporting: <c>0.6:[0.6.0.0,0.7.0.0)</c>.</summary>
    public string DeclaredInterval
    {
        get { return ApiEpoch.ToString() + ":[" + AcceptedMin.ToString() + "," + AcceptedMaxExclusive.ToString() + ")"; }
    }

    /// <summary>Text form used by the compatibility layer, built from a declared requirement.
    /// Validation is total: an unusable declaration produces a code and never a half-built value.</summary>
    public static bool TryCreate(
        string? packageId,
        string? apiEpoch,
        string? acceptedMin,
        string? acceptedMaxExclusive,
        out UsKernelRequirement requirement,
        out UsRequirementRejectionCode rejection)
    {
        requirement = default(UsKernelRequirement);
        rejection = UsRequirementRejectionCode.MissingPackageId;
        var id = UsBootstrapLayer.NormalizePackageId(packageId);
        if (id.Length == 0) return false;

        UsApiEpoch epoch;
        if (string.IsNullOrEmpty(apiEpoch) || !UsApiEpoch.TryParse(apiEpoch, out epoch) || !epoch.IsAssigned)
        {
            rejection = UsRequirementRejectionCode.UnknownApiEpoch;
            return false;
        }

        UsKernelVersion min;
        if (!UsKernelVersion.TryParse(acceptedMin, out min))
        {
            rejection = UsRequirementRejectionCode.InvalidVersionSyntax;
            return false;
        }

        UsKernelVersion max;
        if (!UsKernelVersion.TryParse(acceptedMaxExclusive, out max))
        {
            rejection = UsRequirementRejectionCode.InvalidVersionSyntax;
            return false;
        }

        return TryCreate(id, epoch, min, max, out requirement, out rejection);
    }

    /// <summary>Typed entry point for a caller that already holds parsed values (an existing tool, a
    /// C# host that computed its own bounds). The range rules are the same ones §3.1 re-checks inside
    /// the predicate, so admitting a value here can never make an illegal interval acceptable later.</summary>
    public static bool TryCreate(
        string packageId,
        UsApiEpoch apiEpoch,
        UsKernelVersion acceptedMin,
        UsKernelVersion acceptedMaxExclusive,
        out UsKernelRequirement requirement,
        out UsRequirementRejectionCode rejection)
    {
        requirement = default(UsKernelRequirement);
        rejection = UsRequirementRejectionCode.MissingPackageId;
        var id = UsBootstrapLayer.NormalizePackageId(packageId);
        if (id.Length == 0) return false;

        rejection = UsRequirementRejectionCode.UnknownApiEpoch;
        if (!apiEpoch.IsAssigned) return false;

        rejection = UsRequirementRejectionCode.InvalidRequirementRange;
        // Inverted or empty interval.
        if (acceptedMin.CompareTo(acceptedMaxExclusive) >= 0) return false;
        // Cross-epoch interval: the bounds must live inside the declared epoch.
        if (acceptedMin.CompareTo(apiEpoch.Floor) < 0) return false;
        if (acceptedMaxExclusive.CompareTo(apiEpoch.Ceiling) > 0) return false;

        requirement = new UsKernelRequirement(id, apiEpoch, acceptedMin, acceptedMaxExclusive);
        rejection = UsRequirementRejectionCode.None;
        return true;
    }

    /// <summary>Redundant with <see cref="TryCreate(string, UsApiEpoch, UsKernelVersion, UsKernelVersion, out UsKernelRequirement, out UsRequirementRejectionCode)"/>,
    /// kept for a caller that built the value from another source and must re-check before use.</summary>
    public bool IsWellFormed()
    {
        if (PackageId == null || PackageId.Length == 0) return false;
        if (!ApiEpoch.IsAssigned) return false;
        if (!AcceptedMin.IsAssigned || !AcceptedMaxExclusive.IsAssigned) return false;
        if (AcceptedMin.CompareTo(AcceptedMaxExclusive) >= 0) return false;
        if (AcceptedMin.CompareTo(ApiEpoch.Floor) < 0) return false;
        if (AcceptedMaxExclusive.CompareTo(ApiEpoch.Ceiling) > 0) return false;
        return true;
    }

    public bool Equals(UsKernelRequirement other)
    {
        return string.Equals(PackageId, other.PackageId, StringComparison.Ordinal)
            && ApiEpoch.Equals(other.ApiEpoch)
            && AcceptedMin.Equals(other.AcceptedMin)
            && AcceptedMaxExclusive.Equals(other.AcceptedMaxExclusive);
    }

    public override bool Equals(object? obj)
    {
        return obj is UsKernelRequirement other && Equals(other);
    }

    public override int GetHashCode()
    {
        return (PackageId ?? string.Empty).GetHashCode() ^ ApiEpoch.GetHashCode();
    }

    public override string ToString()
    {
        return PackageId + " " + DeclaredInterval;
    }
}

/// <summary>R as §3.2 step 1 wants it: one legal requirement per canonical packageId, everything
/// else reported with a code. Built eagerly and deterministically - the input sequence order does not
/// affect the outcome, because entries are sorted ordinal-first and identical duplicates collapse
/// before any conflicting duplicate can be seen.</summary>
public sealed class UsRequirementSet
{
    private readonly Dictionary<string, UsKernelRequirement> _byPackageId;
    private readonly List<UsRequirementRejection> _rejections;

    private UsRequirementSet(Dictionary<string, UsKernelRequirement> byPackageId, List<UsRequirementRejection> rejections)
    {
        _byPackageId = byPackageId;
        _rejections = rejections;
    }

    public static UsRequirementSet Build(IEnumerable<UsKernelRequirement>? declaredRequirements)
    {
        var ordered = new List<UsKernelRequirement>();
        if (declaredRequirements != null)
        {
            foreach (var requirement in declaredRequirements) ordered.Add(requirement);
        }
        ordered.Sort(delegate(UsKernelRequirement a, UsKernelRequirement b)
        {
            var byId = string.Compare(a.PackageId, b.PackageId, StringComparison.Ordinal);
            if (byId != 0) return byId;
            // Ordinal, never String.CompareTo: a culture-sensitive comparison would make even the
            // INPUT order depend on the machine locale.
            return string.Compare(a.DeclaredInterval, b.DeclaredInterval, StringComparison.Ordinal);
        });

        var accepted = new Dictionary<string, UsKernelRequirement>(StringComparer.Ordinal);
        var rejections = new List<UsRequirementRejection>();
        // Once a packageId has been seen in conflict it stays unusable for the whole build. Without
        // this, an input such as A(range1), A(range2), A(range2) would note the ambiguity at the second
        // entry, remove A from R, and then RE-ADMIT A(range2) at the third entry as if it were a new
        // package - the outcome would depend on how many duplicates arrived and in what order, which is
        // exactly what §3.2 step 1 forbids.
        var tainted = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < ordered.Count; i++)
        {
            var candidate = ordered[i];
            if (tainted.Contains(candidate.PackageId))
            {
                // Its cause is already recorded once; re-adding a declaration for a package whose
                // demand is unusable must not make it usable again.
                continue;
            }
            UsKernelRequirement existing;
            if (!accepted.TryGetValue(candidate.PackageId, out existing))
            {
                if (!candidate.IsWellFormed())
                {
                    rejections.Add(new UsRequirementRejection(candidate.PackageId, UsRequirementRejectionCode.InvalidRequirementRange,
                        "Requirement was not built through UsKernelRequirement.TryCreate or violates its epoch bound."));
                    tainted.Add(candidate.PackageId);
                    continue;
                }
                accepted[candidate.PackageId] = candidate;
                continue;
            }

            // Same canonical packageId seen again. Identical declarations (the same package enumerated
            // through two roots, or the same manifest read twice) collapse without loss; a genuinely
            // conflicting declaration is ambiguity, and no ordering of the input may decide which one
            // wins.
            if (existing.Equals(candidate))
            {
                rejections.Add(new UsRequirementRejection(candidate.PackageId, UsRequirementRejectionCode.DuplicateIdenticalRequirement,
                    "Identical duplicate declaration collapsed; the requirement is counted once."));
                continue;
            }

            accepted.Remove(candidate.PackageId);
            tainted.Add(candidate.PackageId);
            rejections.Add(new UsRequirementRejection(candidate.PackageId, UsRequirementRejectionCode.AmbiguousDuplicatePackageId,
                "Conflicting declarations " + existing.DeclaredInterval + " and " + candidate.DeclaredInterval + " for one packageId."));
        }

        return new UsRequirementSet(accepted, rejections);
    }

    /// <summary>Admitted R, keyed by canonical packageId.</summary>
    public IReadOnlyDictionary<string, UsKernelRequirement> ByPackageId { get { return _byPackageId; } }

    public IReadOnlyList<UsRequirementRejection> Rejections { get { return _rejections; } }

    public bool HasAmbiguity
    {
        get
        {
            for (var i = 0; i < _rejections.Count; i++)
            {
                if (_rejections[i].Code == UsRequirementRejectionCode.AmbiguousDuplicatePackageId) return true;
            }
            return false;
        }
    }

    /// <summary>The distinct epochs R actually demands, ordinal-ascending. §3.2 step 5's split test
    /// reads "全部活跃纪元" from the requirements, so this is derived from R and never from the order
    /// candidates were discovered in.</summary>
    public IReadOnlyList<UsApiEpoch> ActiveEpochs()
    {
        var epochs = new List<UsApiEpoch>();
        foreach (var pair in _byPackageId)
        {
            if (!ContainsEpoch(epochs, pair.Value.ApiEpoch)) epochs.Add(pair.Value.ApiEpoch);
        }
        epochs.Sort(delegate(UsApiEpoch a, UsApiEpoch b) { return a.CompareTo(b); });
        return epochs;
    }

    /// <summary>PackageIds whose declaration was ambiguous (§3.2 step 1), ordinal-sorted.</summary>
    public IReadOnlyList<string> AmbiguousPackageIds()
    {
        return PackageIdsWith(UsRequirementRejectionCode.AmbiguousDuplicatePackageId);
    }

    /// <summary>Every packageId that declared something this layer could not use: ambiguity, an illegal
    /// interval, an unknown epoch. §3.2 step 5's tail refuses their registration too - an unknown
    /// declaration is not consent, and treating it as consent would be the one way to admit a host the
    /// compatibility rule never actually accepted. Ordinal-sorted, de-duplicated.</summary>
    public IReadOnlyList<string> UnusableDeclarationPackageIds()
    {
        var ids = new List<string>();
        for (var i = 0; i < _rejections.Count; i++)
        {
            var rejection = _rejections[i];
            if (rejection.Code == UsRequirementRejectionCode.DuplicateIdenticalRequirement) continue;
            if (!ids.Contains(rejection.PackageId)) ids.Add(rejection.PackageId);
        }
        ids.Sort(StringComparer.Ordinal);
        return ids;
    }

    private IReadOnlyList<string> PackageIdsWith(UsRequirementRejectionCode code)
    {
        var ids = new List<string>();
        for (var i = 0; i < _rejections.Count; i++)
        {
            if (_rejections[i].Code == code && !ids.Contains(_rejections[i].PackageId)) ids.Add(_rejections[i].PackageId);
        }
        ids.Sort(StringComparer.Ordinal);
        return ids;
    }

    private static bool ContainsEpoch(List<UsApiEpoch> epochs, UsApiEpoch candidate)
    {
        for (var i = 0; i < epochs.Count; i++)
        {
            if (epochs[i].Equals(candidate)) return true;
        }
        return false;
    }
}

/// <summary>A requirement that never entered R, with the code and one ordinal-stable sentence.</summary>
public readonly struct UsRequirementRejection
{
    public UsRequirementRejection(string packageId, UsRequirementRejectionCode code, string detail)
    {
        PackageId = packageId;
        Code = code;
        Detail = detail;
    }

    public string PackageId { get; }
    public UsRequirementRejectionCode Code { get; }
    public string Detail { get; }

    public override string ToString()
    {
        return Code + " " + PackageId + " " + Detail;
    }
}
