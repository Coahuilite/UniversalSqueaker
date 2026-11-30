using System;

namespace UniversalSqueaker.Bootstrap;

/// <summary>The first unmet conjunct of §3.1, or acceptance. Codes, not prose: the same verdict must
/// be usable by the future locator's gate, by the provider-registration refusal of §3.2 step 5 and by
/// a diagnostics line, and none of those may disagree about WHY something was refused.
///
/// <b>What this is not:</b> a load result. <see cref="Accepted"/> means "this requirement tolerates
/// this offer's declared identity on this target", nothing more. It says nothing about the file being
/// readable (that is <see cref="UsOfferAssurance"/>), about the PE assembly graph, about an
/// <c>Attach</c> entry point existing, or about any of them having run.</summary>
public enum UsCompatVerdict
{
    /// <summary>All six conjuncts of §3.1 hold.</summary>
    Accepted = 0,
    /// <summary>Conjunct 1, or an unassigned axis on either side. An unassigned current target is
    /// refused here rather than guessed: this assembly holds no game reference and must not infer the
    /// running target from the process.</summary>
    TargetMismatch = 1,
    /// <summary>Conjunct 2: <c>r.apiEpoch == o.apiEpoch</c>.</summary>
    EpochMismatch = 2,
    /// <summary>Conjunct 3: <c>r.acceptedMin &gt;= EpochFloor(r.apiEpoch)</c>. Reported when a
    /// requirement reached the predicate without passing its own construction rule.</summary>
    RangeBelowEpochFloor = 3,
    /// <summary>Conjunct 4: <c>r.acceptedMaxExclusive &lt;= EpochCeiling(r.apiEpoch)</c>. A
    /// <c>0.6</c> epoch declaring <c>[0.6.0, 0.8.0)</c> lands here, which is §3.1's
    /// <c>InvalidRequirementRange</c> case.</summary>
    RangeAboveEpochCeiling = 4,
    /// <summary>Conjunct 5: <c>o.kernelVersion &gt;= r.acceptedMin</c>.</summary>
    VersionBelowAcceptedMin = 5,
    /// <summary>Conjunct 6: <c>o.kernelVersion &lt; r.acceptedMaxExclusive</c> (upper bound exclusive).</summary>
    VersionAtOrAboveAcceptedMax = 6,
}

/// <summary>The single authority for compatibility (§3.1). Every consumer - carrier election, the
/// standalone controller handshake, provider registration, an author API call gate - reads THIS
/// predicate, so "compatible" cannot mean two things in one process. There is deliberately no second
/// entry point (no range-only helper, no "is same epoch" shortcut) that a caller could use to build a
/// slightly different rule.</summary>
public static class UsKernelCompatibility
{
    /// <summary>Evaluates §3.1 in the written order, so the reported reason is the first conjunct that
    /// actually failed and not an artifact of how the caller phrased the question.</summary>
    public static UsCompatVerdict Evaluate(UsKernelRequirement requirement, UsKernelOffer? offer, UsRuntimeTarget currentTarget)
    {
        if (offer == null) return UsCompatVerdict.TargetMismatch;
        if (!currentTarget.IsAssigned) return UsCompatVerdict.TargetMismatch;
        if (!offer.Target.IsAssigned || !offer.Target.Equals(currentTarget)) return UsCompatVerdict.TargetMismatch;
        if (!requirement.ApiEpoch.IsAssigned) return UsCompatVerdict.EpochMismatch;
        if (!requirement.ApiEpoch.Equals(offer.ApiEpoch)) return UsCompatVerdict.EpochMismatch;
        if (requirement.AcceptedMin.CompareTo(requirement.ApiEpoch.Floor) < 0) return UsCompatVerdict.RangeBelowEpochFloor;
        if (requirement.AcceptedMaxExclusive.CompareTo(requirement.ApiEpoch.Ceiling) > 0) return UsCompatVerdict.RangeAboveEpochCeiling;
        if (offer.KernelVersion.CompareTo(requirement.AcceptedMin) < 0) return UsCompatVerdict.VersionBelowAcceptedMin;
        if (offer.KernelVersion.CompareTo(requirement.AcceptedMaxExclusive) >= 0) return UsCompatVerdict.VersionAtOrAboveAcceptedMax;
        return UsCompatVerdict.Accepted;
    }

    /// <summary>The predicate form of §3.1. Same evaluation, one definition.</summary>
    public static bool Accept(UsKernelRequirement requirement, UsKernelOffer? offer, UsRuntimeTarget currentTarget)
    {
        return Evaluate(requirement, offer, currentTarget) == UsCompatVerdict.Accepted;
    }

    /// <summary>One deterministic sentence for a verdict, used by the report and by any caller that has
    /// to show WHY a package was refused without re-deriving the rule.</summary>
    public static string Describe(UsCompatVerdict verdict)
    {
        switch (verdict)
        {
            case UsCompatVerdict.Accepted: return "declared identity is compatible on this target";
            case UsCompatVerdict.TargetMismatch: return "offer targets another runtime seam, or an axis is unassigned";
            case UsCompatVerdict.EpochMismatch: return "apiEpoch differs between requirement and offer";
            case UsCompatVerdict.RangeBelowEpochFloor: return "acceptedMin escapes below the epoch floor";
            case UsCompatVerdict.RangeAboveEpochCeiling: return "acceptedMaxExclusive escapes above the epoch ceiling";
            case UsCompatVerdict.VersionBelowAcceptedMin: return "kernelVersion is below acceptedMin";
            default: return "kernelVersion is at or above acceptedMaxExclusive";
        }
    }
}
