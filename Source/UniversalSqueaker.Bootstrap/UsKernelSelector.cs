using System;
using System.Collections.Generic;

namespace UniversalSqueaker.Bootstrap;

/// <summary>Which evidence level may enter O (§3.2 step 3's "凡通过静态预检的报价").</summary>
public enum UsOfferAdmission
{
    /// <summary>Production default and the only admitting mode: requires
    /// <see cref="UsOfferAssurance.StaticPreflightPassed"/>. Nothing in this assembly mints that level,
    /// so with today's bytes the pool is EMPTY and the election returns
    /// <see cref="UsSelectionStatus.NoValidCarrier"/>. That fail-closed behaviour is the point: the
    /// election cannot authorize a carrier that has only been hashed.</summary>
    StaticPreflightOnly = 0,
    /// <summary>Explicit READ-ONLY preview: ranks offers this assembly byte-verified from disk
    /// (<see cref="UsOfferAssurance.BytesVerified"/>) or better. The result is marked
    /// <see cref="UsSelectionResult.IsReadOnlyPreview"/>, <see cref="UsSelectionResult.HasSingleCandidate"/>
    /// is false for it, and it can never authorize a binding: it answers "who would win on hash
    /// evidence alone", which is a question for a preflight gate's report, not for §3.3.</summary>
    DigestVerifiedPreview = 1,
    /// <summary>Explicit READ-ONLY preview at the weakest level: declared claims are ranked too. Same
    /// non-authorizing markings as <see cref="DigestVerifiedPreview"/>, and additionally the winner's
    /// <see cref="UsKernelOffer.Assurance"/> may be <see cref="UsOfferAssurance.DeclaredOnly"/>, i.e.
    /// the payload may not even exist.</summary>
    DeclaredPreview = 2,
}

/// <summary>The policy form of the two boundaries this layer must not blur: which evidence may be
/// ELECTED, and which rankings are read-only previews that grant nothing.</summary>
public sealed class UsSelectionPolicy
{
    private UsSelectionPolicy(UsOfferAdmission admission)
    {
        Admission = admission;
    }

    /// <summary>The production setting: full static preflight required, therefore fail-closed until the
    /// PE layer lands.</summary>
    public static UsSelectionPolicy Production { get; } = new UsSelectionPolicy(UsOfferAdmission.StaticPreflightOnly);

    /// <summary>Hash-evidence read-only preview (what A001 called "Diagnosis" at this level).</summary>
    public static UsSelectionPolicy DigestPreview { get; } = new UsSelectionPolicy(UsOfferAdmission.DigestVerifiedPreview);

    /// <summary>Weakest read-only preview: claims included.</summary>
    public static UsSelectionPolicy DeclaredClaimPreview { get; } = new UsSelectionPolicy(UsOfferAdmission.DeclaredPreview);

    public UsOfferAdmission Admission { get; }

    /// <summary>True for every non-production policy. A preview never authorizes a binding, and the
    /// caller cannot turn it off.</summary>
    public bool IsReadOnlyPreview
    {
        get { return Admission != UsOfferAdmission.StaticPreflightOnly; }
    }

    // No "official packageId" knob on purpose. §3.2 step 4's authority inside a conflicting key group
    // comes from the product identity plus the actual standalone layout, so a caller cannot widen it to
    // make their own carrier authoritative; the constant lives at
    // UsBootstrapLayer.OfficialStandalonePackageId and the layout fact at
    // UsKernelOffer.StandaloneAssemblyPresent.
}

/// <summary>The inputs §3.2 keeps apart: what customers demand (R), what carriers offer (O), and which
/// packages the layout already classified as terminal or damaged. Passing them separately is what makes
/// "requirements and offers are independent" representable at all - a damaged carrier removes an entry
/// from O and leaves R untouched, and a legacy monolith is a terminal layout fact rather than one more
/// offer that lost.</summary>
public sealed class UsSelectionRequest
{
    public UsSelectionRequest(
        UsRuntimeTarget currentTarget,
        IEnumerable<UsKernelRequirement>? requirements,
        IEnumerable<UsKernelOffer>? offers,
        IEnumerable<string>? legacyMonolithPackageIds,
        IEnumerable<string>? mixedLegacyAndSplitPackageIds,
        IEnumerable<string>? damagedCarrierPackageIds,
        UsSelectionPolicy? policy)
    {
        CurrentTarget = currentTarget;
        Requirements = requirements;
        Offers = offers;
        LegacyMonolithPackageIds = legacyMonolithPackageIds;
        MixedLegacyAndSplitPackageIds = mixedLegacyAndSplitPackageIds;
        DamagedCarrierPackageIds = damagedCarrierPackageIds;
        Policy = policy ?? UsSelectionPolicy.Production;
    }

    public UsRuntimeTarget CurrentTarget { get; }
    public IEnumerable<UsKernelRequirement>? Requirements { get; }
    public IEnumerable<UsKernelOffer>? Offers { get; }
    public IEnumerable<string>? LegacyMonolithPackageIds { get; }
    public IEnumerable<string>? MixedLegacyAndSplitPackageIds { get; }
    public IEnumerable<string>? DamagedCarrierPackageIds { get; }
    public UsSelectionPolicy Policy { get; }
}

/// <summary>What happened. A terminal status carries no candidate by construction.</summary>
public enum UsSelectionStatus
{
    /// <summary>A single winner exists under the ordering of §3.2 step 5. <b>Selection, not load:</b>
    /// nothing was bound, and <see cref="UsSelectionResult.IsBindingAuthorized"/> is always false.</summary>
    CandidateIdentified = 1,
    /// <summary>O was empty after admission, conflict arbitration and the epoch split (§3.2 step 5).
    /// Every requirement is reported as unsatisfied, because there is nothing to hand to a bind step.</summary>
    NoValidCarrier = 2,
    /// <summary>§3.2 step 2: an identified legacy monolith is present. Terminal - the split-carrier
    /// protocol does not start, and no ordering is attempted.</summary>
    LegacyMonolithIncompatible = 3,
    /// <summary>§2.2: a legacy monolith and a split carrier coexist. Terminal for the same reason; the
    /// same-name type collision already happened during discovery and no later concession undoes it.</summary>
    MixedLegacyAndSplitIncompatible = 4,
}

/// <summary>A candidate together with the derived fact the ordering consumed, so a consumer can audit a
/// ranking instead of trusting it.</summary>
public readonly struct UsRankedCandidate
{
    public UsRankedCandidate(UsKernelOffer offer, int compatibleClientCount, int rank)
    {
        Offer = offer;
        CompatibleClientCount = compatibleClientCount;
        Rank = rank;
    }

    public UsKernelOffer Offer { get; }
    public int CompatibleClientCount { get; }
    /// <summary>1-based position in §3.2 step 5's total order.</summary>
    public int Rank { get; }

    public override string ToString()
    {
        return Rank.ToString() + ". " + Offer.PackageId + " " + Offer.ExactKeyGroup + " clients=" + CompatibleClientCount.ToString() + " " + Offer.Assurance;
    }
}

/// <summary>The outcome of one election. A read-only value: the selection layer keeps no state, is not
/// re-entrant with anything, and holds no reference that could be mistaken for a bound assembly.</summary>
public sealed class UsSelectionResult
{
    internal UsSelectionResult(
        UsSelectionStatus status,
        UsKernelOffer? candidate,
        int candidateCompatibleClientCount,
        int totalRequirementCount,
        bool isReadOnlyPreview,
        bool epochSplitApplied,
        UsApiEpoch electedEpoch,
        IReadOnlyList<UsRankedCandidate> ranked,
        IReadOnlyList<UsOfferExclusion> exclusions,
        IReadOnlyList<UsRequirementRejection> rejectedRequirements,
        IReadOnlyList<string> incompatibleClientPackageIds,
        IReadOnlyList<string> ambiguousRequirementPackageIds,
        IReadOnlyList<string> legacyMonolithPackageIds,
        IReadOnlyList<string> mixedLegacyAndSplitPackageIds,
        IReadOnlyList<string> damagedCarrierPackageIds,
        IReadOnlyList<string> integrityCodes)
    {
        Status = status;
        Candidate = candidate;
        CandidateCompatibleClientCount = candidateCompatibleClientCount;
        TotalRequirementCount = totalRequirementCount;
        IsReadOnlyPreview = isReadOnlyPreview;
        EpochSplitApplied = epochSplitApplied;
        ElectedEpoch = electedEpoch;
        RankedCandidates = ranked;
        ExcludedOffers = exclusions;
        RejectedRequirements = rejectedRequirements;
        IncompatibleClientPackageIds = incompatibleClientPackageIds;
        AmbiguousRequirementPackageIds = ambiguousRequirementPackageIds;
        LegacyMonolithPackageIds = legacyMonolithPackageIds;
        MixedLegacyAndSplitPackageIds = mixedLegacyAndSplitPackageIds;
        DamagedCarrierPackageIds = damagedCarrierPackageIds;
        IntegrityCodes = integrityCodes;
    }

    public UsSelectionStatus Status { get; }
    public UsKernelOffer? Candidate { get; }
    public int CandidateCompatibleClientCount { get; }
    public int TotalRequirementCount { get; }

    /// <summary>True under <see cref="UsOfferAdmission.DigestVerifiedPreview"/> or
    /// <see cref="UsOfferAdmission.DeclaredPreview"/>: the ranking used evidence this layer could not
    /// fully confirm, so it is a read-only preview and never an authorization.</summary>
    public bool IsReadOnlyPreview { get; }

    /// <summary>Hard-wired false, mirroring <see cref="UsBootstrapLayer.GrantsLoadOrBinding"/>. A result
    /// of this layer can never be the reason a caller binds bytes: §3.3's CommitBind re-checks the
    /// loaded-assembly set and Harmony availability for itself.</summary>
    public bool IsBindingAuthorized { get { return UsBootstrapLayer.GrantsLoadOrBinding; } }

    public bool EpochSplitApplied { get; }
    /// <summary>The epoch §3.2 step 5 elected inside, or unset when no split happened.</summary>
    public UsApiEpoch ElectedEpoch { get; }

    public IReadOnlyList<UsRankedCandidate> RankedCandidates { get; }
    public IReadOnlyList<UsOfferExclusion> ExcludedOffers { get; }
    public IReadOnlyList<UsRequirementRejection> RejectedRequirements { get; }
    /// <summary>§3.2 step 5 tail: every customer the winner does not accept. The caller refuses that
    /// package's API/host/provider registration and excludes its declarations (including each
    /// <c>inlineSounds</c> contribution by its own contributor identity) from US input.</summary>
    public IReadOnlyList<string> IncompatibleClientPackageIds { get; }
    public IReadOnlyList<string> AmbiguousRequirementPackageIds { get; }
    public IReadOnlyList<string> LegacyMonolithPackageIds { get; }
    public IReadOnlyList<string> MixedLegacyAndSplitPackageIds { get; }
    public IReadOnlyList<string> DamagedCarrierPackageIds { get; }
    /// <summary>Deterministic machine codes a gate can assert on, e.g.
    /// <c>US_CONFLICTING_BUILD_HASHES</c> (§3.2 step 4), ordinal-sorted.</summary>
    public IReadOnlyList<string> IntegrityCodes { get; }

    /// <summary>Whether one package is THE compatibility answer. False for a terminal status, for a
    /// diagnostic projection and for an empty pool. It still grants nothing: it only says the
    /// compatibility question has exactly one answer.</summary>
    public bool HasSingleCandidate
    {
        get { return Status == UsSelectionStatus.CandidateIdentified && Candidate != null && !IsReadOnlyPreview; }
    }

    /// <summary>One ordinal-stable block for a log sink or a report. Digests appear as their first 12
    /// hex characters only, and no filesystem path is ever included: the same text is as safe in a
    /// shared diagnostic as it is in a local one.</summary>
    public string Describe()
    {
        var lines = new List<string>();
        lines.Add("status=" + Status + " bindingAuthorized=" + IsBindingAuthorized + (IsReadOnlyPreview ? " READ-ONLY-PREVIEW" : string.Empty));
        lines.Add("requirements=" + TotalRequirementCount.ToString() + " ranked=" + RankedCandidates.Count.ToString()
            + " excluded=" + ExcludedOffers.Count.ToString() + " rejectedRequirements=" + RejectedRequirements.Count.ToString());
        if (EpochSplitApplied) lines.Add("epochSplit=maxEpoch(" + ElectedEpoch.ToString() + ")");
        if (Candidate != null)
        {
            lines.Add("candidate=" + Candidate.PackageId + " " + Candidate.ExactKeyGroup + " assurance=" + Candidate.Assurance
                + " origin=" + Candidate.EvidenceOrigin + " standalone=" + Candidate.StandaloneAssemblyPresent
                + " clients=" + CandidateCompatibleClientCount.ToString() + "/" + TotalRequirementCount.ToString()
                + " core=" + ShortDigest(Candidate.DigestCoreOrDeclared) + " kernel=" + ShortDigest(Candidate.DigestKernelOrDeclared));
        }
        for (var i = 0; i < RankedCandidates.Count; i++) lines.Add("rank " + RankedCandidates[i].ToString());
        for (var i = 0; i < ExcludedOffers.Count; i++) lines.Add("excluded " + ExcludedOffers[i].ToString());
        for (var i = 0; i < RejectedRequirements.Count; i++) lines.Add("requirement " + RejectedRequirements[i].ToString());
        if (IncompatibleClientPackageIds.Count > 0) lines.Add("incompatible=" + UsBootstrapLayer.OrdinalList(IncompatibleClientPackageIds));
        if (AmbiguousRequirementPackageIds.Count > 0) lines.Add("ambiguousRequirements=" + UsBootstrapLayer.OrdinalList(AmbiguousRequirementPackageIds));
        if (LegacyMonolithPackageIds.Count > 0) lines.Add("legacyMonolith=" + UsBootstrapLayer.OrdinalList(LegacyMonolithPackageIds));
        if (MixedLegacyAndSplitPackageIds.Count > 0) lines.Add("mixedLegacyAndSplit=" + UsBootstrapLayer.OrdinalList(MixedLegacyAndSplitPackageIds));
        if (DamagedCarrierPackageIds.Count > 0) lines.Add("damagedCarrier=" + UsBootstrapLayer.OrdinalList(DamagedCarrierPackageIds));
        if (IntegrityCodes.Count > 0) lines.Add("codes=" + UsBootstrapLayer.OrdinalList(IntegrityCodes));
        return string.Join(Environment.NewLine, lines.ToArray());
    }

    private static string ShortDigest(string digest)
    {
        if (string.IsNullOrEmpty(digest)) return "-";
        return digest.Length <= 12 ? digest : digest.Substring(0, 12);
    }
}

/// <summary>§3.2 steps 1-5 as one pure function. Two properties are the point of this file:
///
/// <b>No enumeration-order dependence.</b> Every input is sorted by ordinal packageId (and by canonical
/// key text) before any decision, every reported list is ordinal-sorted, and the final ordering is a
/// strict total order whose LAST key is the packageId itself, so equal facts cannot change position
/// when the mod list order changes. §3.2 step 4 states the requirement outright ("绝不依赖加载顺序").
///
/// <b>No load semantics.</b> The function reads no file, hashes nothing, parses no PE and calls into no
/// other assembly. It ranks the inputs a caller already produced, and its result type cannot express
/// "loaded".</summary>
public static class UsKernelSelector
{
    /// <summary>The §3.2 step 4 whole-group rejection code, spelled exactly as the design names it.</summary>
    public const string ConflictingBuildHashesCode = "US_CONFLICTING_BUILD_HASHES";

    public static UsSelectionResult Select(UsSelectionRequest request)
    {
        if (request == null) throw new ArgumentNullException("request");
        var policy = request.Policy;
        var isReadOnlyPreview = policy.IsReadOnlyPreview;

        var legacy = NormalizeIds(request.LegacyMonolithPackageIds);
        var mixed = NormalizeIds(request.MixedLegacyAndSplitPackageIds);
        var damaged = NormalizeIds(request.DamagedCarrierPackageIds);

        var requirementSet = UsRequirementSet.Build(request.Requirements);
        var requirements = requirementSet.ByPackageId;
        var rejectedRequirements = requirementSet.Rejections;
        var ambiguous = requirementSet.AmbiguousPackageIds();
        var unusable = requirementSet.UnusableDeclarationPackageIds();

        // Terminal layout facts first: §3.2 step 2 makes a monolith a stop and not a lost race, and
        // §2.2 makes the mixed monolith-plus-split combination terminal for the same reason.
        if (mixed.Count > 0 || legacy.Count > 0)
        {
            return Build(
                mixed.Count > 0 ? UsSelectionStatus.MixedLegacyAndSplitIncompatible : UsSelectionStatus.LegacyMonolithIncompatible,
                null, 0, requirements.Count, false, false, default(UsApiEpoch),
                new List<UsRankedCandidate>(), new List<UsOfferExclusion>(), rejectedRequirements,
                SortedKeys(requirements), ambiguous, legacy, mixed, damaged, new List<string>());
        }

        // ---- O: one offer per canonical packageId, ordinal-first so no discovery order survives.
        var ordered = new List<UsKernelOffer>();
        if (request.Offers != null)
        {
            foreach (var offer in request.Offers)
            {
                if (offer == null || string.IsNullOrEmpty(offer.PackageId)) continue;
                ordered.Add(offer);
            }
        }
        ordered.Sort(delegate(UsKernelOffer a, UsKernelOffer b)
        {
            var byId = string.Compare(a.PackageId, b.PackageId, StringComparison.Ordinal);
            if (byId != 0) return byId;
            var byKey = string.Compare(a.ExactKeyGroup, b.ExactKeyGroup, StringComparison.Ordinal);
            if (byKey != 0) return byKey;
            var byDigest = string.Compare(a.DigestPair, b.DigestPair, StringComparison.Ordinal);
            if (byDigest != 0) return byDigest;
            // Tie-breaks down to the fields the fold rule compares, so the folding sequence itself never
            // depends on List.Sort stability or on the caller's enumeration order.
            var byKind = ((int)a.ProviderKind).CompareTo((int)b.ProviderKind);
            if (byKind != 0) return byKind;
            var byLevel = UsKernelOffer.EvidenceRank(a.Assurance).CompareTo(UsKernelOffer.EvidenceRank(b.Assurance));
            if (byLevel != 0) return byLevel;
            return a.LocatorProtocol.CompareTo(b.LocatorProtocol);
        });

        var exclusions = new List<UsOfferExclusion>();
        var integrity = new List<string>();
        var unique = new List<UsKernelOffer>();
        var seenIds = new Dictionary<string, int>(StringComparer.Ordinal);
        // Same taint rule as UsRequirementSet.Build: once a packageId's two offers have been found to
        // contradict each other, no later offer for that packageId may re-enter O, otherwise the pool
        // would depend on how many contradictory copies arrived.
        var tainted = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < ordered.Count; i++)
        {
            var offer = ordered[i];
            if (tainted.Contains(offer.PackageId)) continue;
            int index;
            if (!seenIds.TryGetValue(offer.PackageId, out index))
            {
                seenIds[offer.PackageId] = unique.Count;
                unique.Add(offer);
                continue;
            }
            var existing = unique[index];
            // A002 rule: folding is allowed ONLY for one authority, one identity, one evidence level and
            // one protocol. Anything else must be decided by the evidence itself or rejected outright -
            // never by which copy this enumeration happened to see first.
            var sameAuthorityIdentityProtocol = string.Equals(existing.ExactKeyGroup, offer.ExactKeyGroup, StringComparison.Ordinal)
                && existing.ProviderKind == offer.ProviderKind
                && existing.LocatorProtocol == offer.LocatorProtocol;
            var sameLevel = existing.Assurance == offer.Assurance;
            var sameDigest = string.Equals(existing.DigestPair, offer.DigestPair, StringComparison.Ordinal);

            if (sameAuthorityIdentityProtocol && sameLevel && sameDigest)
            {
                // The identical claim handed in twice (same package probed through two roots): counted
                // once, nothing lost.
                exclusions.Add(new UsOfferExclusion(offer.PackageId, UsOfferExclusionCode.DuplicateIdenticalOfferCollapsed,
                    "An identical claim (authority, identity, level, protocol, digests) was already present."));
                continue;
            }

            // Only the evidence level differs, and the digest evidence does not contradict itself (at
            // most one side has a complete pair to contradict with). Keep the genuinely stronger
            // evidence, decided by the level itself.
            var digestsDoNotContradict = sameDigest || !(existing.HasCompleteDigestPair && offer.HasCompleteDigestPair);
            if (sameAuthorityIdentityProtocol && !sameLevel && digestsDoNotContradict)
            {
                var strongerFirst = UsKernelOffer.EvidenceRank(existing.Assurance) >= UsKernelOffer.EvidenceRank(offer.Assurance);
                var keep = strongerFirst ? existing : offer;
                var drop = strongerFirst ? offer : existing;
                if (!strongerFirst) unique[index] = offer;
                exclusions.Add(new UsOfferExclusion(drop.PackageId, UsOfferExclusionCode.WeakerEvidenceSuperseded,
                    "Same authority, identity and protocol at level " + drop.Assurance + "; kept " + keep.Assurance + "."));
                continue;
            }

            // Different identity/digest claims at the same level, or a different authority, protocol or
            // kernel identity for one packageId: nothing here orders them without resorting to discovery
            // sequence, so BOTH leave the pool and the cause is escalated.
            unique.RemoveAt(index);
            seenIds.Remove(offer.PackageId);
            tainted.Add(offer.PackageId);
            integrity.Add(UsOfferExclusionCode.SamePackageConflictingOffers.ToString());
            exclusions.Add(new UsOfferExclusion(existing.PackageId, UsOfferExclusionCode.SamePackageConflictingOffers,
                "Kept " + existing.ExactKeyGroup + "/" + existing.Assurance + "/p" + existing.LocatorProtocol
                    + " versus " + offer.ExactKeyGroup + "/" + offer.Assurance + "/p" + offer.LocatorProtocol + "; both were dropped."));
            exclusions.Add(new UsOfferExclusion(offer.PackageId, UsOfferExclusionCode.SamePackageConflictingOffers,
                "Conflicts with another claim for the same packageId; both were dropped."));
        }

        // A carrier the layout reported damaged keeps its requirement and loses its offer; if an offer
        // nevertheless arrives for it, it is dropped here so "damaged" can never be elected.
        for (var i = unique.Count - 1; i >= 0; i--)
        {
            if (Contains(damaged, unique[i].PackageId))
            {
                exclusions.Add(new UsOfferExclusion(unique[i].PackageId, UsOfferExclusionCode.StandaloneCarrierDamaged,
                    "The layout reported this carrier damaged; its requirement stays in R."));
                unique.RemoveAt(i);
            }
        }

        // ---- Admission: evidence level, then target. The target test runs on the pool as well, so a
        // foreign-target offer never occupies a key group and never participates in a hash tie.
        var pool = new List<UsKernelOffer>();
        for (var i = 0; i < unique.Count; i++)
        {
            var offer = unique[i];
            if (!request.CurrentTarget.IsAssigned || !offer.Target.Equals(request.CurrentTarget))
            {
                exclusions.Add(new UsOfferExclusion(offer.PackageId, UsOfferExclusionCode.TargetMismatch,
                    "Offer targets " + offer.Target.FrameworkName + ", election runs for " + request.CurrentTarget.FrameworkName + "."));
                continue;
            }
            if (!MeetsAdmission(offer, policy.Admission))
            {
                exclusions.Add(new UsOfferExclusion(offer.PackageId, UsOfferExclusionCode.DeclaredOnlyNotAdmitted,
                    "Assurance " + offer.Assurance + " is below the policy's required evidence level."));
                continue;
            }
            pool.Add(offer);
        }

        if (pool.Count == 0)
        {
            return Build(UsSelectionStatus.NoValidCarrier, null, 0, requirements.Count, isReadOnlyPreview, false, default(UsApiEpoch),
                new List<UsRankedCandidate>(), exclusions, rejectedRequirements, SortedKeys(requirements), ambiguous, legacy, mixed, damaged, integrity);
        }

        // ---- §3.2 step 4: digest-conflict arbitration inside each exact key group.
        var groups = new Dictionary<string, List<UsKernelOffer>>(StringComparer.Ordinal);
        var groupOrder = new List<string>();
        for (var i = 0; i < pool.Count; i++)
        {
            var key = pool[i].ExactKeyGroup;
            List<UsKernelOffer>? members;
            if (!groups.TryGetValue(key, out members) || members == null)
            {
                members = new List<UsKernelOffer>();
                groups[key] = members;
                groupOrder.Add(key);
            }
            members.Add(pool[i]);
        }
        groupOrder.Sort(StringComparer.Ordinal);

        var survived = new List<UsKernelOffer>();
        for (var g = 0; g < groupOrder.Count; g++)
        {
            var members = groups[groupOrder[g]];
            var distinctDigests = new List<string>();
            for (var i = 0; i < members.Count; i++)
            {
                if (!distinctDigests.Contains(members[i].DigestPair)) distinctDigests.Add(members[i].DigestPair);
            }
            if (distinctDigests.Count <= 1)
            {
                for (var i = 0; i < members.Count; i++) survived.Add(members[i]);
                continue;
            }
            UsKernelOffer? official = null;
            for (var i = 0; i < members.Count; i++)
            {
                if (members[i].IsVerifiedOfficialStandalone) { official = members[i]; break; }
            }
            if (official != null)
            {
                for (var i = 0; i < members.Count; i++)
                {
                    if (ReferenceEquals(members[i], official)) continue;
                    exclusions.Add(new UsOfferExclusion(members[i].PackageId, UsOfferExclusionCode.ConflictingBuildHashes,
                        "Inside exact key " + members[i].ExactKeyGroup + " the verified official standalone digest is authoritative."));
                }
                survived.Add(official);
                continue;
            }
            // No official offer in this group: the WHOLE group is rejected, and no ordering key of
            // §3.2 step 5 is consulted for it. Guessing here would pick a build by load position.
            integrity.Add(ConflictingBuildHashesCode);
            for (var i = 0; i < members.Count; i++)
            {
                exclusions.Add(new UsOfferExclusion(members[i].PackageId, UsOfferExclusionCode.ConflictingBuildHashes,
                    "Exact key group " + members[i].ExactKeyGroup + " rejected entirely: no verified official offer inside it."));
            }
        }

        if (survived.Count == 0)
        {
            return Build(UsSelectionStatus.NoValidCarrier, null, 0, requirements.Count, isReadOnlyPreview, false, default(UsApiEpoch),
                new List<UsRankedCandidate>(), exclusions, rejectedRequirements, SortedKeys(requirements), ambiguous, legacy, mixed, damaged, integrity);
        }

        // ---- §3.2 step 5, first half: a genuine cross-epoch split elects inside the highest epoch.
        var activeEpochs = requirementSet.ActiveEpochs();
        var epochSplitApplied = false;
        var electedEpoch = default(UsApiEpoch);
        var considered = survived;
        if (activeEpochs.Count > 0)
        {
            var anyCoversAll = false;
            for (var i = 0; i < survived.Count && !anyCoversAll; i++)
            {
                if (CoversEveryActiveEpoch(survived[i], requirements, activeEpochs, request.CurrentTarget)) anyCoversAll = true;
            }
            if (!anyCoversAll)
            {
                var highest = survived[0].ApiEpoch;
                for (var i = 1; i < survived.Count; i++)
                {
                    if (survived[i].ApiEpoch.CompareTo(highest) > 0) highest = survived[i].ApiEpoch;
                }
                var restricted = new List<UsKernelOffer>();
                for (var i = 0; i < survived.Count; i++)
                {
                    if (survived[i].ApiEpoch.Equals(highest)) { restricted.Add(survived[i]); continue; }
                    exclusions.Add(new UsOfferExclusion(survived[i].PackageId, UsOfferExclusionCode.EpochSplitEliminated,
                        "Genuine epoch split: only offers of epoch " + highest.ToString() + " are considered."));
                }
                if (restricted.Count > 0)
                {
                    epochSplitApplied = true;
                    electedEpoch = highest;
                    considered = restricted;
                }
            }
        }

        if (considered.Count == 0)
        {
            return Build(UsSelectionStatus.NoValidCarrier, null, 0, requirements.Count, isReadOnlyPreview, epochSplitApplied, electedEpoch,
                new List<UsRankedCandidate>(), exclusions, rejectedRequirements, SortedKeys(requirements), ambiguous, legacy, mixed, damaged, integrity);
        }

        // ---- §3.2 step 5, second half: |S(o)| per offer, then the four-level total order.
        var ranked = new List<UsRankedCandidate>();
        for (var i = 0; i < considered.Count; i++)
        {
            var offer = considered[i];
            var count = 0;
            foreach (var pair in requirements)
            {
                if (UsKernelCompatibility.Accept(pair.Value, offer, request.CurrentTarget)) count++;
            }
            ranked.Add(new UsRankedCandidate(offer, count, 0));
        }
        ranked.Sort(delegate(UsRankedCandidate a, UsRankedCandidate b) { return CompareRank(a, b); });
        for (var i = 0; i < ranked.Count; i++)
        {
            ranked[i] = new UsRankedCandidate(ranked[i].Offer, ranked[i].CompatibleClientCount, i + 1);
        }

        var winner = ranked[0].Offer;
        var incompatible = new List<string>();
        foreach (var pair in requirements)
        {
            if (!UsKernelCompatibility.Accept(pair.Value, winner, request.CurrentTarget)) incompatible.Add(pair.Key);
        }
        // An unusable declaration has no known compatibility answer, so it cannot be counted as
        // accepted: the package joins the refused-registration set and keeps its own list for the cause.
        for (var i = 0; i < unusable.Count; i++)
        {
            if (!incompatible.Contains(unusable[i])) incompatible.Add(unusable[i]);
        }
        incompatible.Sort(StringComparer.Ordinal);

        return Build(
            UsSelectionStatus.CandidateIdentified,
            winner,
            ranked[0].CompatibleClientCount,
            requirements.Count,
            isReadOnlyPreview,
            epochSplitApplied,
            electedEpoch,
            ranked,
            exclusions,
            rejectedRequirements,
            incompatible,
            ambiguous,
            legacy,
            mixed,
            damaged,
            integrity);
    }

    private static bool MeetsAdmission(UsKernelOffer offer, UsOfferAdmission admission)
    {
        switch (admission)
        {
            case UsOfferAdmission.StaticPreflightOnly:
                return offer.Assurance == UsOfferAssurance.StaticPreflightPassed;
            case UsOfferAdmission.DigestVerifiedPreview:
                return offer.Assurance == UsOfferAssurance.BytesVerified
                    || offer.Assurance == UsOfferAssurance.StaticPreflightPassed;
            default:
                return true;
        }
    }

    /// <summary>"被全部活跃纪元接受": for every epoch R actually demands, at least one requirement of
    /// that epoch accepts this offer. An offer carries one epoch, so this is what §3.2 step 5 means by
    /// a genuine cross-breaking-epoch split.</summary>
    private static bool CoversEveryActiveEpoch(
        UsKernelOffer offer,
        IReadOnlyDictionary<string, UsKernelRequirement> requirements,
        IReadOnlyList<UsApiEpoch> activeEpochs,
        UsRuntimeTarget currentTarget)
    {
        for (var e = 0; e < activeEpochs.Count; e++)
        {
            var covered = false;
            foreach (var pair in requirements)
            {
                if (!pair.Value.ApiEpoch.Equals(activeEpochs[e])) continue;
                if (UsKernelCompatibility.Accept(pair.Value, offer, currentTarget)) { covered = true; break; }
            }
            if (!covered) return false;
        }
        return true;
    }

    /// <summary>The four-level total order of §3.2 step 5, in its written precedence. Level 4 (ordinal
    /// packageId) is what makes it a strict total order: after offer de-duplication two surviving
    /// offers can never share a packageId, so no comparison returns 0 for distinct candidates.</summary>
    private static int CompareRank(UsRankedCandidate a, UsRankedCandidate b)
    {
        if (a.CompatibleClientCount != b.CompatibleClientCount) return a.CompatibleClientCount > b.CompatibleClientCount ? -1 : 1;
        var byVersion = b.Offer.KernelVersion.CompareTo(a.Offer.KernelVersion);
        if (byVersion != 0) return byVersion;
        var verifiedA = a.Offer.IsVerifiedOfficialStandalone;
        var verifiedB = b.Offer.IsVerifiedOfficialStandalone;
        if (verifiedA != verifiedB) return verifiedA ? -1 : 1;
        return string.Compare(a.Offer.PackageId, b.Offer.PackageId, StringComparison.Ordinal);
    }

    private static UsSelectionResult Build(
        UsSelectionStatus status,
        UsKernelOffer? candidate,
        int candidateCompatibleClientCount,
        int totalRequirementCount,
        bool isReadOnlyPreview,
        bool epochSplitApplied,
        UsApiEpoch electedEpoch,
        List<UsRankedCandidate> ranked,
        List<UsOfferExclusion> exclusions,
        IReadOnlyList<UsRequirementRejection> rejectedRequirements,
        IReadOnlyList<string> incompatibleClientPackageIds,
        IReadOnlyList<string> ambiguousRequirementPackageIds,
        IReadOnlyList<string> legacyMonolithPackageIds,
        IReadOnlyList<string> mixedLegacyAndSplitPackageIds,
        IReadOnlyList<string> damagedCarrierPackageIds,
        List<string> integrity)
    {
        exclusions.Sort(delegate(UsOfferExclusion a, UsOfferExclusion b)
        {
            var byId = string.Compare(a.PackageId, b.PackageId, StringComparison.Ordinal);
            if (byId != 0) return byId;
            return a.Code.CompareTo(b.Code);
        });
        integrity.Sort(StringComparer.Ordinal);
        return new UsSelectionResult(
            status,
            candidate,
            candidateCompatibleClientCount,
            totalRequirementCount,
            isReadOnlyPreview && status == UsSelectionStatus.CandidateIdentified,
            epochSplitApplied,
            electedEpoch,
            ranked,
            exclusions,
            rejectedRequirements,
            incompatibleClientPackageIds,
            ambiguousRequirementPackageIds,
            legacyMonolithPackageIds,
            mixedLegacyAndSplitPackageIds,
            damagedCarrierPackageIds,
            integrity);
    }

    private static IReadOnlyList<string> NormalizeIds(IEnumerable<string>? ids)
    {
        var list = new List<string>();
        if (ids == null) return list;
        foreach (var raw in ids)
        {
            var id = UsBootstrapLayer.NormalizePackageId(raw);
            if (id.Length > 0 && !list.Contains(id)) list.Add(id);
        }
        list.Sort(StringComparer.Ordinal);
        return list;
    }

    private static bool Contains(IReadOnlyList<string> values, string candidate)
    {
        for (var i = 0; i < values.Count; i++)
        {
            if (string.Equals(values[i], candidate, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    private static IReadOnlyList<string> SortedKeys(IReadOnlyDictionary<string, UsKernelRequirement> requirements)
    {
        var keys = new List<string>();
        foreach (var pair in requirements) keys.Add(pair.Key);
        keys.Sort(StringComparer.Ordinal);
        return keys;
    }
}
