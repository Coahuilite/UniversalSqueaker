using System;

namespace UniversalSqueaker.Bootstrap;

/// <summary>Who ships a carrier. The distinction is load-bearing twice: only the official standalone
/// may break a digest tie inside its exact key group (§3.2 step 4), and only it is ranked by
/// <c>isVerifiedOfficialStandalone</c> (§3.2 step 5, key 3).</summary>
public enum UsKernelProviderKind
{
    /// <summary>The official standalone US package. Established only by BOTH the canonical
    /// <c>packageId</c> AND an actual standalone assembly on disk - see
    /// <see cref="UsKernelOffer.IsVerifiedOfficialStandalone"/>. Never established by a declaration.</summary>
    OfficialStandalone = 1,
    /// <summary>A drop-in kernel carrier shipped by any package, including the official package when it
    /// carries no standalone assembly in the probed layout.</summary>
    EmbeddedCarrier = 2,
}

/// <summary>HOW MUCH evidence backs an offer. "The manifest says so" and "this assembly read the bytes
/// and matched them" are different facts, and a missing file is not a healthy carrier. The layer NEVER
/// infers a higher level from a lower one, and <see cref="BytesVerified"/> can only be minted by
/// <c>UsModPackageProbe</c> inside this assembly from an actual bounded disk read of BOTH payloads -
/// there is no public factory that accepts a caller-supplied digest pair and returns a verified offer
/// (that was the A002 finding: a public TryCreate with two digest arguments let any caller
/// self-certify, which is exactly what §3.2 step 3 forbids).</summary>
public enum UsOfferAssurance
{
    /// <summary>A claim only: the package states a kernel identity (and may even state digests), but
    /// this assembly did not confirm the payload bytes. A fact about a declaration, never a candidate
    /// that may bind, and never admitted by production.</summary>
    DeclaredOnly = 1,
    /// <summary>Both payload files were read ONCE, bounded, by this assembly, SHA-256 computed over
    /// those in-memory bytes, and equal to the declared digests. Hash evidence only: nothing was parsed
    /// as PE, so this level can only ever be RANKED IN A READ-ONLY PREVIEW
    /// (<see cref="UsOfferAdmission.DigestVerifiedPreview"/>), never elected for binding.</summary>
    BytesVerified = 2,
    /// <summary>Reserved for the static PE/metadata half of §3.2 step 3 (PE machine, TargetFramework
    /// attribute, AssemblyDef identity, the strict AssemblyRef whitelist, and the exact <c>Attach</c>
    /// MethodDef signature). The internal binding entry authenticates the exact complete images
    /// against the official release catalogue produced by these checks. External observations
    /// cannot mint this evidence.</summary>
    StaticPreflightPassed = 3,
}

/// <summary>Why an offer did not enter O (§3.2 steps 2-4).</summary>
public enum UsOfferExclusionCode
{
    /// <summary>Not excluded (the value on a success path).</summary>
    None = 0,
    /// <summary>§3.2 step 2: a carrier whose payload could not be confirmed by an actual read. Only the
    /// offer is eliminated; the requirement stays in R. The identified legacy monolith is NOT this code
    /// - it is the terminal <see cref="UsSelectionStatus.LegacyMonolithIncompatible"/>.</summary>
    StandaloneCarrierDamaged = 2,
    /// <summary>A manifest exists but cannot produce an identity (bad field, unknown epoch, malformed
    /// interval). Recorded as a defect, never silently treated as no carrier.</summary>
    ManifestDefective = 3,
    /// <summary>Declared digests did not match the bytes this assembly read: a tamper/rotation signal,
    /// and strictly not healthy.</summary>
    DigestMismatch = 6,
    /// <summary>The manifest's <c>targetFramework</c> and <c>rimWorldVersion</c> contradict each other
    /// or the probed target, so no axis can be trusted.</summary>
    TargetContradiction = 7,
    /// <summary>Offer for another runtime target than the one being elected for (§3.1 conjunct 1).</summary>
    TargetMismatch = 8,
    /// <summary>The offer's evidence level is below what the admission allows. Under production
    /// (<see cref="UsOfferAdmission.StaticPreflightOnly"/>) a mere declaration or disk digest
    /// match never suffices.</summary>
    DeclaredOnlyNotAdmitted = 9,
    /// <summary>§3.2 step 4: more than one distinct verified digest pair inside one exact key group and
    /// no official offer in that group, so the WHOLE group is rejected without ordering ("绝不依赖加载
    /// 顺序").</summary>
    ConflictingBuildHashes = 10,
    /// <summary>Two offers for one canonical packageId assert different authority, protocol, identity
    /// or digests in a way that is not merely a difference of evidence strength. Undecidable without
    /// discovery order, so BOTH are dropped (§3.2 step 4).</summary>
    SamePackageConflictingOffers = 11,
    /// <summary>An offer whose kernel epoch has no defined contract-assembly name
    /// (<see cref="UsApiEpoch.TryContractToken"/>): the PE gate that would follow has nothing to check
    /// against, so the identity is unresolvable rather than merely old.</summary>
    EpochNamingUndefined = 12,
    /// <summary>A non-canonical packageId claiming the official standalone carrier kind.</summary>
    OfficialIdentityClaimRejected = 13,
    /// <summary>Several byte-identical claims for one packageId (same authority, same identity, same
    /// evidence level, same protocol): counted once. The ONLY folding rule - a difference in evidence
    /// level, carrier kind or protocol is never folded by arrival order.</summary>
    DuplicateIdenticalOfferCollapsed = 14,
    /// <summary>§3.2 step 5: a genuine cross-epoch split was detected, so offers outside the highest
    /// epoch present are not considered for this election.</summary>
    EpochSplitEliminated = 15,
    /// <summary>Two claims for one packageId that agree on authority, protocol and digests but differ
    /// only in evidence level: the genuinely STRONGER evidence is kept deterministically (the ranking
    /// is decided by evidence, not by which copy was seen first) and the weaker one is recorded here.</summary>
    WeakerEvidenceSuperseded = 16,
    /// <summary>An official-packageId carrier with no standalone assembly in the probed layout. Not a
    /// rejection: the kind is downgraded to <see cref="UsKernelProviderKind.EmbeddedCarrier"/> and this
    /// code is reported so the reader can see that the official-standalone privilege does NOT apply.</summary>
    OfficialStandaloneLayoutAbsent = 17,
}

/// <summary>An excluded offer: the package, the code, and one deterministic sentence. Never a path:
/// the report must not carry a player's or an author's local filesystem layout (AGENTS.md privacy
/// rule).</summary>
public readonly struct UsOfferExclusion
{
    public UsOfferExclusion(string packageId, UsOfferExclusionCode code, string detail)
    {
        PackageId = packageId;
        Code = code;
        Detail = detail;
    }

    public string PackageId { get; }
    public UsOfferExclusionCode Code { get; }
    public string Detail { get; }

    public override string ToString()
    {
        return Code + " " + PackageId + " " + Detail;
    }
}

/// <summary>A kernel carrier a package offers (§3.2 steps 2-5). An offer is a CLAIM plus, at most, the
/// digest evidence THIS assembly gathered from disk. It is never a loaded assembly, never an MVID, and
/// never a readiness stage: <see cref="Assurance"/> says exactly how far the evidence goes, and
/// <see cref="EvidenceOrigin"/> says where it came from.</summary>
public sealed class UsKernelOffer
{
    /// <summary>Where <see cref="Assurance"/> came from. Distinguishing the two matters because a
    /// preview ranking must be able to tell "this assembly read the bytes" from "somebody typed them
    /// in", and because only DiskRead can ever carry BytesVerified.</summary>
    public enum UsEvidenceOrigin
    {
        /// <summary>Declared through the public surface: a claim, never verification.</summary>
        Declared = 0,
        /// <summary>Produced by <c>UsModPackageProbe</c> in this assembly from an actual bounded read
        /// of both payload files.</summary>
        DiskRead = 1,
    }

    private UsKernelOffer(
        string packageId,
        UsKernelProviderKind providerKind,
        UsApiEpoch apiEpoch,
        UsKernelVersion kernelVersion,
        UsRuntimeTarget target,
        int locatorProtocol,
        UsOfferAssurance assurance,
        UsEvidenceOrigin origin,
        bool standaloneAssemblyPresent,
        string declaredCoreSha256,
        string declaredKernelSha256,
        string readCoreSha256,
        string readKernelSha256)
    {
        PackageId = packageId;
        ProviderKind = providerKind;
        ApiEpoch = apiEpoch;
        KernelVersion = kernelVersion;
        Target = target;
        LocatorProtocol = locatorProtocol;
        Assurance = assurance;
        EvidenceOrigin = origin;
        StandaloneAssemblyPresent = standaloneAssemblyPresent;
        DeclaredCoreSha256 = declaredCoreSha256;
        DeclaredKernelSha256 = declaredKernelSha256;
        ReadCoreSha256 = readCoreSha256;
        ReadKernelSha256 = readKernelSha256;
    }

    public string PackageId { get; }
    public UsKernelProviderKind ProviderKind { get; }
    public UsApiEpoch ApiEpoch { get; }
    public UsKernelVersion KernelVersion { get; }
    public UsRuntimeTarget Target { get; }

    /// <summary>The manifest's declared <c>locatorProtocol</c>, carried for the report. Membership in
    /// the active locator's <c>SupportedProtocols</c> set is §2.1's rule and is applied by the probe
    /// (which holds the set), never inferred from the number itself. This slice has no locator, so an
    /// unset set is recorded as unvalidated rather than passed.</summary>
    public int LocatorProtocol { get; }

    public UsOfferAssurance Assurance { get; private set; }
    internal byte[]? CoreImage { get; private set; }
    internal byte[]? KernelImage { get; private set; }

    // Identity is established by the fixed trusted image, never the package's declarations.
    // The retained arrays are exactly those read and hashed by UsModPackageProbe.
    internal bool Authenticate(string coreName, string kernelName, byte[] coreImage, byte[] kernelImage)
    {
        if (Assurance != UsOfferAssurance.BytesVerified
            || !OfficialPair.Accepts(this, coreName, kernelName)) return false;
        CoreImage = coreImage; KernelImage = kernelImage;
        Assurance = UsOfferAssurance.StaticPreflightPassed;
        return true;
    }

    /// <summary>Provenance of <see cref="Assurance"/>; <see cref="UsOfferAssurance.BytesVerified"/> is
    /// only ever paired with <see cref="UsEvidenceOrigin.DiskRead"/>.</summary>
    public UsEvidenceOrigin EvidenceOrigin { get; }

    /// <summary>Whether <c>UniversalSqueaker.Standalone.dll</c> was actually found in this package's
    /// probed layout. False for every declared-only offer, because a claim cannot establish a layout.</summary>
    public bool StandaloneAssemblyPresent { get; }

    /// <summary>As written by the manifest (or as declared by a caller), lowercase hex or empty.</summary>
    public string DeclaredCoreSha256 { get; }
    public string DeclaredKernelSha256 { get; }

    /// <summary>Computed by this assembly from the single bounded read, empty unless a read happened.
    /// A declared digest is never copied into these fields, so no caller can launder a claim into
    /// evidence.</summary>
    public string ReadCoreSha256 { get; }
    public string ReadKernelSha256 { get; }

    /// <summary>§3.2 step 5, ordering key 3. All four halves must hold: the official packageId, the
    /// official standalone kind, an ACTUAL standalone assembly on disk, and evidence above a bare
    /// claim. A damaged official carrier therefore keeps no privilege, and a third-party package cannot
    /// obtain it by writing a label.</summary>
    public bool IsVerifiedOfficialStandalone
    {
        get
        {
            return ProviderKind == UsKernelProviderKind.OfficialStandalone
                && Assurance != UsOfferAssurance.DeclaredOnly
                && StandaloneAssemblyPresent
                && EvidenceOrigin == UsEvidenceOrigin.DiskRead
                && string.Equals(PackageId, UsBootstrapLayer.OfficialStandalonePackageId, StringComparison.Ordinal);
        }
    }

    /// <summary>The full grouping key of §3.2 step 4: <c>(targetFramework, apiEpoch, kernelVersion)</c>
    /// as canonical text, so grouping is ordinal and never depends on a discovered order.</summary>
    public string ExactKeyGroup
    {
        get { return Target.FrameworkName + "|" + ApiEpoch.ToString() + "|" + KernelVersion.ToString(); }
    }

    /// <summary>The digest pair this offer can stand behind: what this assembly read when it read
    /// something, otherwise what was declared. Empty parts stay empty - they are "no evidence", never
    /// a zero that could compare equal to another zero.</summary>
    public string DigestPair
    {
        get
        {
            if (ReadCoreSha256.Length == 64 && ReadKernelSha256.Length == 64) return ReadCoreSha256 + "/" + ReadKernelSha256;
            return DeclaredCoreSha256 + "/" + DeclaredKernelSha256;
        }
    }

    /// <summary>Same preference as <see cref="DigestPair"/>, per half, for reporting. Read evidence is
    /// shown when it exists so a report never displays a mere claim as if it were a measurement.</summary>
    public string DigestCoreOrDeclared
    {
        get { return ReadCoreSha256.Length == 64 ? ReadCoreSha256 : DeclaredCoreSha256; }
    }

    public string DigestKernelOrDeclared
    {
        get { return ReadKernelSha256.Length == 64 ? ReadKernelSha256 : DeclaredKernelSha256; }
    }

    /// <summary>Whether this offer stands behind a full 64+64 hex digest pair at all. The fold rule
    /// needs it: "no complete pair" is absence of evidence, which is NOT the same thing as a
    /// contradicting pair, and only a real contradiction between two complete pairs is undecidable
    /// without an ordering the design forbids.</summary>
    public bool HasCompleteDigestPair
    {
        get { return DigestCoreOrDeclared.Length == 64 && DigestKernelOrDeclared.Length == 64; }
    }

    /// <summary>Evidence strength order used ONLY to decide which of two otherwise-agreeing claims for
    /// one packageId is the real one. A higher rank never means "admitted": admission is
    /// <see cref="UsOfferAdmission"/>'s question.</summary>
    public static int EvidenceRank(UsOfferAssurance assurance)
    {
        return (int)assurance;
    }

    /// <summary>The only public constructor: an external declaration (an author tool, a host's own
    /// claim) that is ALWAYS <see cref="UsOfferAssurance.DeclaredOnly"/>. It takes no digest pair, so
    /// it cannot assert verification, and production admission
    /// (<see cref="UsOfferAdmission.StaticPreflightOnly"/>) never ranks it.</summary>
    public static bool TryCreateDeclared(
        string? packageId,
        string? providerKind,
        string? apiEpoch,
        string? kernelVersion,
        string? targetFramework,
        string? rimWorldVersion,
        string? locatorProtocol,
        out UsKernelOffer? offer,
        out UsOfferExclusionCode exclusion,
        out string detail)
    {
        UsKernelProviderKind kind;
        UsApiEpoch epoch;
        UsKernelVersion version;
        UsRuntimeTarget target;
        int protocol;
        if (!ValidateIdentity(packageId, providerKind, apiEpoch, kernelVersion, targetFramework, rimWorldVersion,
                locatorProtocol, false, out offer, out kind, out epoch, out version, out target, out protocol,
                out exclusion, out detail))
        {
            return false;
        }
        offer = new UsKernelOffer(CanonicalOf(packageId), kind, epoch, version, target, protocol,
            UsOfferAssurance.DeclaredOnly, UsEvidenceOrigin.Declared, false,
            string.Empty, string.Empty, string.Empty, string.Empty);
        return true;
    }

    /// <summary>The only path to <see cref="UsOfferAssurance.BytesVerified"/>: internal, so it is
    /// reachable exclusively from <c>UsModPackageProbe</c> inside this assembly, and it requires the
    /// digests this assembly computed plus the standalone-layout fact it observed. On success a
    /// non-empty <paramref name="detail"/> is a NOTE (see
    /// <see cref="UsOfferExclusionCode.OfficialStandaloneLayoutAbsent"/>), not a failure.</summary>
    internal static bool TryCreateFromDisk(
        string packageId,
        string? providerKind,
        string? apiEpoch,
        string? kernelVersion,
        string? targetFramework,
        string? rimWorldVersion,
        string? locatorProtocol,
        string? declaredCoreSha256,
        string? declaredKernelSha256,
        string readCoreSha256,
        string readKernelSha256,
        bool standaloneAssemblyPresent,
        out UsKernelOffer? offer,
        out UsOfferExclusionCode exclusion,
        out string detail)
    {
        UsKernelProviderKind kind;
        UsApiEpoch epoch;
        UsKernelVersion version;
        UsRuntimeTarget target;
        int protocol;
        if (!ValidateIdentity(packageId, providerKind, apiEpoch, kernelVersion, targetFramework, rimWorldVersion,
                locatorProtocol, standaloneAssemblyPresent, out offer, out kind, out epoch, out version, out target,
                out protocol, out exclusion, out detail))
        {
            return false;
        }

        string note = string.Empty;
        if (kind == UsKernelProviderKind.OfficialStandalone && !standaloneAssemblyPresent)
        {
            // Both halves are required for the official standalone identity. The canonical packageId is
            // there; the layout is not, so this is an embedded drop-in carrier of the official package
            // and gets no official privilege.
            kind = UsKernelProviderKind.EmbeddedCarrier;
            note = UsOfferExclusionCode.OfficialStandaloneLayoutAbsent + " canonical packageId without "
                + UsBootstrapLayer.StandaloneAssemblyFileName + "; ranked as an embedded carrier.";
        }

        var declaredCore = UsBootstrapLayer.NormalizeSha256(declaredCoreSha256);
        var declaredKernel = UsBootstrapLayer.NormalizeSha256(declaredKernelSha256);
        var readCore = UsBootstrapLayer.NormalizeSha256(readCoreSha256);
        var readKernel = UsBootstrapLayer.NormalizeSha256(readKernelSha256);

        var assurance = UsOfferAssurance.DeclaredOnly;
        if (readCore.Length == 64 && readKernel.Length == 64)
        {
            if (declaredCore.Length != 64 || declaredKernel.Length != 64)
            {
                // The bytes were read but there is no declared pair to cross-check them against, so
                // "verified" is unavailable by definition. The offer stays a claim, and the digests this
                // assembly did compute are kept on it so a report can show the gap instead of hiding it.
                if (note.Length == 0)
                {
                    detail = "Payload digests were computed but the manifest declared no pair to "
                        + "cross-check; kept as a claim, not verification.";
                }
            }
            else if (string.Equals(declaredCore, readCore, StringComparison.Ordinal)
                && string.Equals(declaredKernel, readKernel, StringComparison.Ordinal))
            {
                assurance = UsOfferAssurance.BytesVerified;
            }
            else
            {
                exclusion = UsOfferExclusionCode.DigestMismatch;
                detail = "Declared digests do not match the bytes this assembly read.";
                return false;
            }
        }
        else if (note.Length == 0 && detail.Length == 0)
        {
            detail = readCore.Length == 0 && readKernel.Length == 0
                ? "Payload bytes were not read completely, so no digest pair exists."
                : "Only part of the payload digest pair could be computed.";
        }

        offer = new UsKernelOffer(CanonicalOf(packageId), kind, epoch, version, target, protocol,
            assurance, UsEvidenceOrigin.DiskRead, standaloneAssemblyPresent,
            declaredCore, declaredKernel, readCore, readKernel);
        exclusion = UsOfferExclusionCode.None;
        if (note.Length > 0) detail = detail.Length == 0 ? note : note + " " + detail;
        return true;
    }

    /// <summary>Shared identity validation for both paths. Every rule is §3.2 step 3's field set; the
    /// two entries differ only in what they are allowed to claim afterwards.</summary>
    private static bool ValidateIdentity(
        string? packageId,
        string? providerKind,
        string? apiEpoch,
        string? kernelVersion,
        string? targetFramework,
        string? rimWorldVersion,
        string? locatorProtocol,
        bool standaloneAssemblyPresent,
        out UsKernelOffer? offer,
        out UsKernelProviderKind kind,
        out UsApiEpoch epoch,
        out UsKernelVersion version,
        out UsRuntimeTarget target,
        out int protocol,
        out UsOfferExclusionCode exclusion,
        out string detail)
    {
        offer = null;
        kind = UsKernelProviderKind.EmbeddedCarrier;
        epoch = default(UsApiEpoch);
        version = default(UsKernelVersion);
        target = UsRuntimeTarget.Unknown;
        protocol = 0;
        exclusion = UsOfferExclusionCode.ManifestDefective;
        detail = string.Empty;

        var id = UsBootstrapLayer.NormalizePackageId(packageId);
        if (id.Length == 0)
        {
            detail = "No packageId could be read from the package.";
            return false;
        }

        bool officialClaimConflict;
        if (!TryProviderKind(providerKind, id, standaloneAssemblyPresent, out kind, out officialClaimConflict, out detail))
        {
            exclusion = officialClaimConflict
                ? UsOfferExclusionCode.OfficialIdentityClaimRejected
                : UsOfferExclusionCode.ManifestDefective;
            if (!officialClaimConflict && detail.Length == 0) detail = "providerKind is not a known value.";
            return false;
        }

        if (!UsApiEpoch.TryParse(apiEpoch, out epoch) || !epoch.IsAssigned)
        {
            exclusion = UsOfferExclusionCode.ManifestDefective;
            detail = "apiEpoch is absent or is not an epoch.";
            return false;
        }

        string token;
        if (!epoch.TryContractToken(out token))
        {
            exclusion = UsOfferExclusionCode.EpochNamingUndefined;
            detail = "Epoch " + epoch.ToString() + " has no frozen contracts-assembly name.";
            return false;
        }

        if (!UsKernelVersion.TryParse(kernelVersion, out version))
        {
            exclusion = UsOfferExclusionCode.ManifestDefective;
            detail = "kernelVersion does not parse.";
            return false;
        }

        if (!UsRuntimeTarget.TryParseFramework(targetFramework, out target) || !target.IsAssigned)
        {
            exclusion = UsOfferExclusionCode.TargetContradiction;
            detail = "targetFramework is absent or is not one of the two supported seams.";
            return false;
        }
        if (!target.MatchesRimWorldVersion(rimWorldVersion))
        {
            exclusion = UsOfferExclusionCode.TargetContradiction;
            detail = "targetFramework " + target.FrameworkName + " contradicts rimWorldVersion '"
                + (rimWorldVersion ?? string.Empty) + "'.";
            return false;
        }

        var protocolText = locatorProtocol == null ? string.Empty : locatorProtocol.Trim();
        if (protocolText.Length == 0 || !int.TryParse(protocolText, out protocol) || protocol < 1)
        {
            exclusion = UsOfferExclusionCode.ManifestDefective;
            detail = "locatorProtocol is absent or is not a positive integer.";
            return false;
        }

        exclusion = UsOfferExclusionCode.None;
        return true;
    }

    private static string CanonicalOf(string? packageId)
    {
        return UsBootstrapLayer.NormalizePackageId(packageId);
    }

    private static bool TryProviderKind(
        string? raw,
        string canonicalPackageId,
        bool standaloneAssemblyPresent,
        out UsKernelProviderKind kind,
        out bool officialClaimConflict,
        out string detail)
    {
        kind = UsKernelProviderKind.EmbeddedCarrier;
        officialClaimConflict = false;
        detail = string.Empty;
        var text = raw == null ? string.Empty : raw.Trim().ToLowerInvariant();
        var canonical = string.Equals(canonicalPackageId, UsBootstrapLayer.OfficialStandalonePackageId, StringComparison.Ordinal);
        if (text.Length == 0)
        {
            // Absent vocabulary: derive from what is actually true on disk plus the canonical identity,
            // never from a self-reported label.
            kind = canonical && standaloneAssemblyPresent
                ? UsKernelProviderKind.OfficialStandalone
                : UsKernelProviderKind.EmbeddedCarrier;
            return true;
        }
        if (text == "officialstandalone" || text == "standalone")
        {
            if (!canonical)
            {
                officialClaimConflict = true;
                detail = "A non-canonical packageId declared the official standalone carrier kind.";
                return false;
            }
            // The canonical packageId may still be shipping only a drop-in; TryCreateFromDisk downgrades
            // that case and reports OfficialStandaloneLayoutAbsent.
            kind = UsKernelProviderKind.OfficialStandalone;
            return true;
        }
        if (text == "embeddedcarrier" || text == "embedded" || text == "dropin")
        {
            kind = UsKernelProviderKind.EmbeddedCarrier;
            return true;
        }
        return false;
    }

    public override string ToString()
    {
        return PackageId + " " + ExactKeyGroup + " " + Assurance + " " + EvidenceOrigin;
    }
}
