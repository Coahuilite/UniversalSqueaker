using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Xml;

namespace UniversalSqueaker.Hosting;

/// <summary>A layout fact about one package, with no compatibility meaning attached to it. The
/// selector decides compatibility; this only says what the layout is, because §3.2 step 2 makes the
/// three shapes behave differently: an identified monolith stops the protocol, a damaged standalone
/// loses its OFFER and keeps its REQUIREMENT, and a mixed layout stops for the same reason the
/// monolith does.</summary>
internal enum UsPackageCarrierClassification
{
    /// <summary>Nothing readable identified the package.</summary>
    UnidentifiedPackage = 0,
    /// <summary>No legacy monolith, no US kernel carrier: an ordinary customer mod (or a mod whose
    /// demand was handed to the discovery layer by a caller instead of a manifest).</summary>
    NoUsCarrier = 1,
    /// <summary>§3.2 step 2 terminal: the monolith binary layout with no split carrier beside it.</summary>
    LegacyMonolithIncompatible = 2,
    /// <summary>§2.2 terminal: a monolith and a split carrier in one package.</summary>
    MixedLegacyAndSplitIncompatible = 3,
    /// <summary>The official standalone layout, with a manifest and payload evidence.</summary>
    StandaloneCarrierPresent = 4,
    /// <summary>§3.2 step 2: <c>UniversalSqueaker.dll</c> is there but <c>UsKernel/</c> is
    /// missing or its payload could not be confirmed. Only the offer is lost.</summary>
    StandaloneCarrierDamaged = 5,
    /// <summary>An embedded drop-in carrier with manifest and payload evidence.</summary>
    EmbeddedCarrierPresent = 6,
    /// <summary>An embedded carrier whose manifest exists but whose payload cannot be confirmed. The
    /// requirement, when present, is kept.</summary>
    EmbeddedCarrierDamaged = 7,
}

/// <summary>A layout-level observation. Codes, plus a sentence that never contains a path.</summary>
internal enum UsProbeNoteCode
{
    IdentityMissing = 1,
    LoadFoldersAbsent = 2,
    /// <summary>Offline probes cannot resolve conditions that depend on the active mod set.</summary>
    ConditionalLoadFolderSkipped = 3,
    ManifestAbsent = 4,
    ManifestUnreadable = 5,
    ManifestMalformed = 6,
    ManifestUnknownElement = 7,
    /// <summary>§3.2 step 3's confinement rule was violated by a declared payload name.</summary>
    PayloadNameNotConfined = 8,
    PayloadAbsent = 9,
    PayloadUnbounded = 10,
    PayloadDigestComputed = 11,
    OfferRejected = 12,
    RequirementRejected = 13,
    AssembliesScanFailed = 14,
    /// <summary>The manifest declared a different packageId than the package's own
    /// <c>About/About.xml</c>. The layout identity wins: a carrier may not rename its owner, because
    /// §3.2 step 4's official-hash rule is keyed on who shipped the package.</summary>
    IdentityMismatch = 15,
    /// <summary>The offer stands on its declaration alone: the payload was absent, incomplete, or the
    /// manifest declared no digest pair to compare. Recorded instead of being upgraded to health.</summary>
    DeclaredIdentityOnly = 16,
    /// <summary>No active locator has published a supported protocol set, so the declared
    /// <c>locatorProtocol</c> was recorded and NOT validated (§2.1 is a later slice).</summary>
    LocatorProtocolUnvalidated = 17,
    /// <summary>A locator did publish a set and the declared protocol is not a member of it.</summary>
    LocatorProtocolUnsupported = 18,
    /// <summary>The canonical official packageId shipped a kernel drop-in but no
    /// <c>UniversalSqueaker.dll</c>, so the carrier is ranked as an embedded drop-in and gets
    /// no official-standalone privilege (§3.2 step 4-5). Recorded instead of being silently absorbed.</summary>
    OfficialStandaloneLayoutAbsent = 19,
}

/// <summary>One note: code plus detail. Recorded in encounter order and copied verbatim into the
/// report, so a reader can see what the probe actually touched instead of inferring it from a status.</summary>
internal readonly struct UsProbeNote
{
    public UsProbeNote(UsProbeNoteCode code, string detail)
    {
        Code = code;
        Detail = detail;
    }

    public UsProbeNoteCode Code { get; }
    public string Detail { get; }

    public override string ToString()
    {
        return Code + " " + Detail;
    }
}

/// <summary>The bounded, non-executing read settings for one probe run.</summary>
internal sealed class UsProbeOptions
{
    private UsProbeOptions(UsRuntimeTarget target, long maxPayloadBytes, long maxManifestBytes, IReadOnlyList<int>? supportedLocatorProtocols)
    {
        Target = target;
        MaxPayloadBytes = maxPayloadBytes;
        MaxManifestBytes = maxManifestBytes;
        SupportedLocatorProtocols = supportedLocatorProtocols;
    }

    public UsRuntimeTarget Target { get; }
    /// <summary>§3.2 step 3 "单次读入受限字节": above this, no digest is computed and the offer is not
    /// healthy. A file is never hashed from a second, reopened read.</summary>
    public long MaxPayloadBytes { get; }
    public long MaxManifestBytes { get; }

    /// <summary>Exact protocol membership. Offline probes can leave the set unassigned.</summary>
    public IReadOnlyList<int>? SupportedLocatorProtocols { get; }

    public static UsProbeOptions ForTarget(UsRuntimeTarget target)
    {
        return new UsProbeOptions(target, UsBootstrapLayer.DefaultMaxPayloadBytes, 64L * 1024L, null);
    }

    public UsProbeOptions WithPayloadBound(long maxPayloadBytes)
    {
        if (maxPayloadBytes < 1L) maxPayloadBytes = 1L;
        return new UsProbeOptions(Target, maxPayloadBytes, MaxManifestBytes, SupportedLocatorProtocols);
    }

    /// <summary>The seam the frozen locator fills in once §2.1 exists. Membership is exact: an empty
    /// array means "a locator exists and supports nothing", which rejects every carrier, whereas null
    /// means "no locator has published a set at all".</summary>
    public UsProbeOptions WithSupportedLocatorProtocols(IReadOnlyList<int>? supportedProtocols)
    {
        return new UsProbeOptions(Target, MaxPayloadBytes, MaxManifestBytes, supportedProtocols ?? new int[0]);
    }
}

/// <summary>What one package contributed: its layout classification, at most one offer, at most one
/// requirement, and the notes that explain any of them.</summary>
internal sealed class UsPackageProbeResult
{
    internal UsPackageProbeResult(
        string packageId,
        UsPackageCarrierClassification classification,
        UsKernelOffer? offer,
        UsKernelRequirement? requirement,
        List<UsProbeNote> notes,
        int manifestPrioritySlot)
    {
        PackageId = packageId;
        Classification = classification;
        Offer = offer;
        Requirement = requirement;
        Notes = notes;
        ManifestPrioritySlot = manifestPrioritySlot;
    }

    /// <summary>Canonical packageId, or empty when the layout could not name the package.</summary>
    public string PackageId { get; }
    public UsPackageCarrierClassification Classification { get; }
    public UsKernelOffer? Offer { get; }
    /// <summary>Present when the package declared a kernel demand of its own (§3.2 step 1 keeps this
    /// independent of <see cref="Offer"/>: a damaged carrier still demands what it demanded).</summary>
    public UsKernelRequirement? Requirement { get; }
    public IReadOnlyList<UsProbeNote> Notes { get; }
    /// <summary>Index inside the probed folder priority order where the manifest was found, or -1.
    /// A slot index and not a path, so the evidence is reproducible without leaking a location.</summary>
    public int ManifestPrioritySlot { get; }

    public bool IsTerminalForElection
    {
        get
        {
            return Classification == UsPackageCarrierClassification.LegacyMonolithIncompatible
                || Classification == UsPackageCarrierClassification.MixedLegacyAndSplitIncompatible;
        }
    }
}

/// <summary>Use the game’s resolved package identity and folder order for binding.
/// An offline probe derives folder order for diagnosis only.</summary>
internal static class UsModPackageProbe
{
    /// <summary>The offline diagnostic entry: it reads a package directory from disk and derives the
    /// folder order from the package's own <c>LoadFolders.xml</c>, the way the game would if it loaded
    /// this package for the probed target. The derivation is a guess, not a game decision, and the
    /// two ways it can be wrong are recorded instead of smoothed over: a folder carrying a
    /// <c>required*/disallowed*</c> condition leaves as <see cref="UsProbeNoteCode.ConditionalLoadFolderSkipped"/>
    /// (only the active mod set resolves it), and a missing or unreadable <c>LoadFolders.xml</c> leaves
    /// as <see cref="UsProbeNoteCode.LoadFoldersAbsent"/>. A caller therefore gets an observation about
    /// a directory, never an admission: nothing that arrived through this entry may be the reason a
    /// carrier is loaded or bound at runtime. §3.2's runtime question is answered from the game's own
    /// order, which is <see cref="ProbeContentFolders"/>.</summary>
    public static UsPackageProbeResult ProbeOfflinePackageRoot(string packageRootDirectory, UsProbeOptions options)
    {
        if (options == null) throw new ArgumentNullException("options");
        var notes = new List<UsProbeNote>();
        var folders = ResolveFolderOrder(packageRootDirectory, options.Target, notes);
        return ProbeCore(packageRootDirectory, folders, null, options, notes);
    }

    /// <summary>The in-process shape: <c>mod.foldersToLoadDescendingOrder</c> (slot 0 highest priority)
    /// plus the game's own <c>mod.RootDir</c> for the identity file. Pass
    /// <c>mod.PackageId</c> when the caller already has it; the layout is then not trusted to disagree.</summary>
    public static UsPackageProbeResult ProbeContentFolders(
        string packageRootDirectory,
        IReadOnlyList<string> foldersInPriorityOrder,
        string? declaredPackageId,
        UsProbeOptions options)
    {
        if (options == null) throw new ArgumentNullException("options");
        if (foldersInPriorityOrder == null) throw new ArgumentNullException("foldersInPriorityOrder");
        var notes = new List<UsProbeNote>();
        var folders = new List<string>();
        for (var i = 0; i < foldersInPriorityOrder.Count; i++)
        {
            var folder = foldersInPriorityOrder[i];
            if (!string.IsNullOrEmpty(folder)) folders.Add(folder!);
        }
        return ProbeCore(packageRootDirectory, folders, declaredPackageId, options, notes);
    }

    internal static UsPackageProbeResult ProbeForBinding(string root, IReadOnlyList<string> folders, string packageId, UsProbeOptions options)
        => ProbeCore(root, new List<string>(folders), packageId, options, new List<UsProbeNote>(), true);

    private static UsPackageProbeResult ProbeCore(
        string packageRootDirectory,
        List<string> folders,
        string? declaredPackageId,
        UsProbeOptions options,
        List<UsProbeNote> notes, bool authenticate = false)
    {
        var packageId = UsBootstrapLayer.NormalizePackageId(declaredPackageId);
        if (packageId.Length == 0) packageId = ReadPackageId(packageRootDirectory, notes);
        if (packageId.Length == 0)
        {
            return new UsPackageProbeResult(string.Empty, UsPackageCarrierClassification.UnidentifiedPackage, null, null, notes, -1);
        }

        bool hasMonolith, hasStandalone;
        ScanAssemblies(folders, out hasMonolith, out hasStandalone, notes);

        int manifestSlot;
        string? manifestDirectory;
        var declaration = FindManifest(folders, options, notes, out manifestSlot, out manifestDirectory);

        var requirement = ReadRequirement(packageId, folders, options, declaration, notes);

        if (hasMonolith && !hasStandalone && declaration == null)
        {
            notes.Add(new UsProbeNote(UsProbeNoteCode.OfferRejected, "Legacy monolith layout: no split carrier, no manifest."));
            return new UsPackageProbeResult(packageId, UsPackageCarrierClassification.LegacyMonolithIncompatible, null,
                requirement, notes, -1);
        }
        if (hasMonolith)
        {
            notes.Add(new UsProbeNote(UsProbeNoteCode.OfferRejected, "Monolith binary present beside a split carrier."));
            return new UsPackageProbeResult(packageId, UsPackageCarrierClassification.MixedLegacyAndSplitIncompatible, null,
                requirement, notes, manifestSlot);
        }

        if (declaration == null)
        {
            if (hasStandalone)
            {
                notes.Add(new UsProbeNote(UsProbeNoteCode.ManifestAbsent, "Standalone carrier without a readable UsKernel manifest."));
                return new UsPackageProbeResult(packageId, UsPackageCarrierClassification.StandaloneCarrierDamaged, null, requirement, notes, -1);
            }
            return new UsPackageProbeResult(packageId, UsPackageCarrierClassification.NoUsCarrier, null, requirement, notes, -1);
        }

        foreach (var unknown in declaration.UnknownElements)
        {
            notes.Add(new UsProbeNote(UsProbeNoteCode.ManifestUnknownElement, unknown));
        }

        // The layout identity is authoritative: a manifest may not rename the package that ships it,
        // because §3.2 step 4's official-digest rule is keyed on WHO shipped the carrier.
        var manifestDeclaredId = UsBootstrapLayer.NormalizePackageId(declaration.PackageId);
        if (manifestDeclaredId.Length > 0 && !string.Equals(manifestDeclaredId, packageId, StringComparison.Ordinal))
        {
            notes.Add(new UsProbeNote(UsProbeNoteCode.IdentityMismatch, "Manifest declares '" + manifestDeclaredId + "'; the package identity is used."));
        }

        if ((manifestDeclaredId.Length != 0 && manifestDeclaredId != packageId)
            || declaration.UnknownElements.Any(x => x.StartsWith("duplicate:", StringComparison.Ordinal)
                && x is not ("duplicate:acceptedMin" or "duplicate:acceptedMaxExclusive")))
        {
            notes.Add(new UsProbeNote(UsProbeNoteCode.OfferRejected, "AmbiguousCarrierIdentity"));
            return new UsPackageProbeResult(packageId, hasStandalone ? UsPackageCarrierClassification.StandaloneCarrierDamaged
                : UsPackageCarrierClassification.EmbeddedCarrierDamaged, null, requirement, notes, manifestSlot);
        }

        var coreName = declaration.CoreFile;
        var kernelName = declaration.KernelFile;
        if (!UsKernelManifestReader.IsConfinedFileName(coreName) || !UsKernelManifestReader.IsConfinedFileName(kernelName))
        {
            notes.Add(new UsProbeNote(UsProbeNoteCode.PayloadNameNotConfined,
                "Declared payload names must be single confined file names; the manifest was not followed further."));
            return new UsPackageProbeResult(packageId,
                hasStandalone ? UsPackageCarrierClassification.StandaloneCarrierDamaged : UsPackageCarrierClassification.EmbeddedCarrierDamaged,
                null, requirement, notes, manifestSlot);
        }

        string? verifiedCore, verifiedKernel;
        byte[] coreImage = Array.Empty<byte>(), kernelImage = Array.Empty<byte>();
        bool payloadOk = ReadPayloadDigests(manifestDirectory!, coreName!, kernelName!, options, notes,
            out verifiedCore, out verifiedKernel, out coreImage, out kernelImage);

        // Only exact protocol membership qualifies for binding.
        int declaredProtocol;
        var protocolDeclared = int.TryParse(Trimmed(declaration.LocatorProtocol), out declaredProtocol) && declaredProtocol >= 1;
        var supportedProtocols = options.SupportedLocatorProtocols;
        if (supportedProtocols == null)
        {
            notes.Add(new UsProbeNote(UsProbeNoteCode.LocatorProtocolUnvalidated,
                "Declared locatorProtocol '" + declaration.LocatorProtocol + "' was recorded, not validated: no active locator set exists."));
        }
        else if (protocolDeclared && !ContainsProtocol(supportedProtocols, declaredProtocol))
        {
            notes.Add(new UsProbeNote(UsProbeNoteCode.LocatorProtocolUnsupported,
                "Declared locatorProtocol " + declaredProtocol.ToString() + " is not a member of the active set."));
            return new UsPackageProbeResult(packageId,
                hasStandalone ? UsPackageCarrierClassification.StandaloneCarrierDamaged : UsPackageCarrierClassification.EmbeddedCarrierDamaged,
                null, requirement, notes, manifestSlot);
        }

        UsKernelOffer? offer = null;
        UsOfferExclusionCode exclusion;
        string detail;
        // The only route to BytesVerified: this assembly's own bounded read (verifiedCore/verifiedKernel)
        // plus the layout fact it observed (hasStandalone). A caller outside this assembly cannot reach
        // this method, so nobody can hand in two digest pairs and self-certify.
        var built = UsKernelOffer.TryCreateFromDisk(
            packageId,
            declaration.ProviderKind.Length > 0 ? declaration.ProviderKind : null,
            declaration.ApiEpoch,
            declaration.KernelVersion,
            declaration.TargetFramework,
            declaration.RimWorldVersion,
            declaration.LocatorProtocol,
            declaration.CoreSha256,
            declaration.KernelSha256,
            verifiedCore ?? string.Empty,
            verifiedKernel ?? string.Empty,
            hasStandalone,
            out offer,
            out exclusion,
            out detail);

        if (!built)
        {
            notes.Add(new UsProbeNote(UsProbeNoteCode.OfferRejected, exclusion + " " + detail));
            return new UsPackageProbeResult(packageId,
                hasStandalone ? UsPackageCarrierClassification.StandaloneCarrierDamaged : UsPackageCarrierClassification.EmbeddedCarrierDamaged,
                null, requirement, notes, manifestSlot);
        }

        if (offer == null)
        {
            // Unreachable through TryCreateFromDisk's contract, but the probe must not hand the selector
            // a reference it cannot explain, so the safe answer is "no offer" and a note.
            notes.Add(new UsProbeNote(UsProbeNoteCode.OfferRejected, "Offer construction returned without a value."));
            return new UsPackageProbeResult(packageId, UsPackageCarrierClassification.EmbeddedCarrierDamaged, null,
                requirement, notes, manifestSlot);
        }

        if (authenticate && !offer.Authenticate(coreName!, kernelName!, coreImage, kernelImage))
        {
            notes.Add(new UsProbeNote(UsProbeNoteCode.OfferRejected,
                "OfficialPairRejected:" + options.Target.FrameworkName + ":" + offer.KernelVersion));
            return new UsPackageProbeResult(packageId,
                hasStandalone ? UsPackageCarrierClassification.StandaloneCarrierDamaged : UsPackageCarrierClassification.EmbeddedCarrierDamaged,
                null, requirement, notes, manifestSlot);
        }

        if (detail.Length > 0 && detail.IndexOf("OfficialStandaloneLayoutAbsent", StringComparison.Ordinal) >= 0)
        {
            // The canonical packageId shipped a drop-in with no standalone assembly: reported, not
            // hidden, and the offer carries no official privilege.
            notes.Add(new UsProbeNote(UsProbeNoteCode.OfficialStandaloneLayoutAbsent, detail));
        }

        if (offer.Assurance == UsOfferAssurance.DeclaredOnly)
        {
            notes.Add(new UsProbeNote(payloadOk ? UsProbeNoteCode.DeclaredIdentityOnly : UsProbeNoteCode.PayloadAbsent,
                "Declared identity only: " + (detail.Length > 0 ? detail : "no complete declared digest pair.")));
        }
        else
        {
            notes.Add(new UsProbeNote(UsProbeNoteCode.PayloadDigestComputed,
                authenticate
                    ? "Both exact payload images matched the trusted official preflight catalogue; nothing was loaded."
                    : "Both payload digests matched the declaration; nothing was parsed as PE and nothing was loaded."));
        }

        var classification = hasStandalone
            ? (offer.Assurance == UsOfferAssurance.DeclaredOnly
                ? UsPackageCarrierClassification.StandaloneCarrierDamaged
                : UsPackageCarrierClassification.StandaloneCarrierPresent)
            : (offer.Assurance == UsOfferAssurance.DeclaredOnly
                ? UsPackageCarrierClassification.EmbeddedCarrierDamaged
                : UsPackageCarrierClassification.EmbeddedCarrierPresent);

        return new UsPackageProbeResult(packageId, classification, offer, requirement, notes, manifestSlot);
    }

    /// <summary>§3.2 step 1: a demand is read from whatever the package declared, and its validity is
    /// the requirement type's business. A rejected demand is recorded and dropped; the carrier side is
    /// untouched, which is exactly the independence the step requires.</summary>
    private static UsKernelRequirement? ReadRequirement(string packageId, List<string> folders, UsProbeOptions options,
        UsKernelManifestDeclaration? manifest, List<UsProbeNote> notes)
    {
        UsKernelRequirement? demand = manifest?.DeclaresRequirement == true ? TryRequirement(packageId, manifest, notes) : null;
        foreach (string folder in folders)
        {
            var path = Path.Combine(folder, UsBootstrapLayer.KernelDirectoryName, UsBootstrapLayer.RequirementFileName);
            if (!File.Exists(path)) continue;
            if (!TryReadBounded(path, options.MaxManifestBytes, notes, out var bytes, UsProbeNoteCode.RequirementRejected))
                return Reject("RequirementUnreadable");
            var declaration = UsKernelManifestReader.ReadFromBytes(bytes, "UsKernelRequirement").Declaration;
            if (declaration == null || !declaration.DeclaresRequirement) return Reject("InvalidRequirement");
            var separate = TryRequirement(packageId, declaration, notes);
            if (separate == null) return null;
            if (demand.HasValue && !separate.Value.Equals(demand.Value)) return Reject("ConflictingRequirements");
            demand = separate;
        }
        if (notes.Exists(n => n.Code == UsProbeNoteCode.RequirementRejected)) return null;
        if (!demand.HasValue && notes.Exists(n => n.Code is UsProbeNoteCode.ManifestMalformed or UsProbeNoteCode.ManifestUnreadable))
            return Reject("UnverifiableRequirement");
        return demand;

        UsKernelRequirement? Reject(string reason)
        {
            notes.Add(new UsProbeNote(UsProbeNoteCode.RequirementRejected, reason));
            return null;
        }
    }

    private static UsKernelRequirement? TryRequirement(string packageId, UsKernelManifestDeclaration? declaration, List<UsProbeNote> notes)
    {
        if (declaration == null || !declaration.DeclaresRequirement) return null;
        if (declaration.UnknownElements.Any(x => x is "duplicate:apiEpoch" or "duplicate:acceptedMin"
            or "duplicate:acceptedMaxExclusive" or "duplicate:packageId")
            || (declaration.PackageId.Length > 0 && UsBootstrapLayer.NormalizePackageId(declaration.PackageId) != packageId))
        {
            notes.Add(new UsProbeNote(UsProbeNoteCode.RequirementRejected, "AmbiguousRequirement"));
            return null;
        }
        UsKernelRequirement requirement;
        UsRequirementRejectionCode rejection;
        if (!UsKernelRequirement.TryCreate(packageId, declaration.ApiEpoch, declaration.AcceptedMin, declaration.AcceptedMaxExclusive, out requirement, out rejection))
        {
            // Recorded, never repaired: an interval that leaves its epoch is §3.1's
            // InvalidRequirementRange case, and silently clamping it would make a wrong declaration
            // look like a compatible one. The carrier side is untouched either way.
            notes.Add(new UsProbeNote(UsProbeNoteCode.RequirementRejected, rejection + " declared "
                + declaration.ApiEpoch + " [" + declaration.AcceptedMin + "," + declaration.AcceptedMaxExclusive + ")"));
            return null;
        }
        return requirement;
    }

    private static string ReadPackageId(string packageRootDirectory, List<UsProbeNote> notes)
    {
        var path = Path.Combine(Path.Combine(packageRootDirectory, UsBootstrapLayer.AboutDirectoryName), UsBootstrapLayer.AboutFileName);
        if (!File.Exists(path))
        {
            notes.Add(new UsProbeNote(UsProbeNoteCode.IdentityMissing, "About/About.xml could not be found."));
            return string.Empty;
        }
        byte[] bytes;
        if (!TryReadBounded(path, 64L * 1024L, notes, out bytes, UsProbeNoteCode.IdentityMissing)) return string.Empty;
        XmlDocument document;
        try
        {
            document = UsPackageXml.Read(bytes);
        }
        catch (Exception error)
        {
            notes.Add(new UsProbeNote(UsProbeNoteCode.IdentityMissing, "About/About.xml is not well-formed XML: " + error.GetType().Name));
            return string.Empty;
        }
        var node = document.DocumentElement == null ? null : document.DocumentElement.SelectSingleNode("packageId");
        var raw = node == null ? string.Empty : (node.InnerText ?? string.Empty);
        var id = UsBootstrapLayer.NormalizePackageId(raw);
        if (id.Length == 0) notes.Add(new UsProbeNote(UsProbeNoteCode.IdentityMissing, "About/About.xml carries no packageId."));
        return id;
    }

    /// <summary>Approximate the game’s folder priority for offline layout observations.</summary>
    private static List<string> ResolveFolderOrder(string packageRootDirectory, UsRuntimeTarget target, List<UsProbeNote> notes)
    {
        var folders = new List<string>();
        var loadFoldersPath = Path.Combine(packageRootDirectory, UsBootstrapLayer.LoadFoldersFileName);
        if (File.Exists(loadFoldersPath))
        {
            byte[] bytes;
            if (TryReadBounded(loadFoldersPath, 64L * 1024L, notes, out bytes, UsProbeNoteCode.LoadFoldersAbsent))
            {
                XmlDocument document;
                var matched = false;
                try
                {
                    document = UsPackageXml.Read(bytes);
                    var root = document.DocumentElement;
                    if (root != null && target.IsAssigned)
                    {
                        var wanted = "v" + target.GameVersionFolder;
                        var child = root.FirstChild;
                        var names = new List<string>();
                        var conditional = false;
                        while (child != null)
                        {
                            if (child.NodeType == XmlNodeType.Element && string.Equals(child.Name, wanted, StringComparison.OrdinalIgnoreCase))
                            {
                                var folderChild = child.FirstChild;
                                while (folderChild != null)
                                {
                                    if (folderChild.NodeType == XmlNodeType.Element)
                                    {
                                        if (folderChild.Attributes != null && (folderChild.Attributes["requiredAnyOfPackageIds"] != null
                                            || folderChild.Attributes["requiredAllOfPackageIds"] != null
                                            || folderChild.Attributes["disallowedAnyOfPackageIds"] != null))
                                        {
                                            conditional = true;
                                        }
                                        else
                                        {
                                            names.Add((folderChild.InnerText ?? string.Empty).Trim());
                                        }
                                    }
                                    folderChild = folderChild.NextSibling;
                                }
                                matched = true;
                            }
                            child = child.NextSibling;
                        }
                        if (conditional) notes.Add(new UsProbeNote(UsProbeNoteCode.ConditionalLoadFolderSkipped, wanted));
                        for (var i = names.Count - 1; i >= 0; i--)
                        {
                            folders.Add(MapFolder(packageRootDirectory, names[i]));
                        }
                    }
                }
                catch (Exception error)
                {
                    notes.Add(new UsProbeNote(UsProbeNoteCode.LoadFoldersAbsent, "LoadFolders.xml is not well-formed XML: " + error.GetType().Name));
                }
                if (matched && folders.Count > 0)
                {
                    if (!folders.Contains(packageRootDirectory)) folders.Add(packageRootDirectory);
                    return folders;
                }
            }
        }
        else
        {
            notes.Add(new UsProbeNote(UsProbeNoteCode.LoadFoldersAbsent, "No LoadFolders.xml; the default per-target order was used."));
        }

        folders.Clear();
        if (target.IsAssigned)
        {
            var versioned = Path.Combine(packageRootDirectory, target.GameVersionFolder);
            if (Directory.Exists(versioned)) folders.Add(versioned);
        }
        var common = Path.Combine(packageRootDirectory, UsBootstrapLayer.CommonDirectoryName);
        if (Directory.Exists(common)) folders.Add(common);
        folders.Add(packageRootDirectory);
        return folders;
    }

    private static string Trimmed(string? raw)
    {
        return raw == null ? string.Empty : raw.Trim();
    }

    private static bool ContainsProtocol(IReadOnlyList<int> protocols, int candidate)
    {
        for (var i = 0; i < protocols.Count; i++)
        {
            if (protocols[i] == candidate) return true;
        }
        return false;
    }

    private static string MapFolder(string packageRootDirectory, string name)
    {
        if (name.Length == 0 || name == "/" || name == "\\") return packageRootDirectory;
        var trimmed = name.TrimStart('/', '\\');
        if (trimmed.Length == 0) return packageRootDirectory;
        // A declared folder must stay inside the package: the probe never follows an absolute or
        // parent-escaping folder out of the directory it was given.
        if (Path.IsPathRooted(trimmed)) return packageRootDirectory;
        if (trimmed.IndexOf("..", StringComparison.Ordinal) >= 0) return packageRootDirectory;
        return Path.Combine(packageRootDirectory, trimmed);
    }

    private static UsKernelManifestDeclaration? FindManifest(
        List<string> folders,
        UsProbeOptions options,
        List<UsProbeNote> notes,
        out int manifestSlot,
        out string? manifestDirectory)
    {
        manifestSlot = -1;
        manifestDirectory = null;
        for (var i = 0; i < folders.Count; i++)
        {
            var directory = Path.Combine(folders[i], UsBootstrapLayer.KernelDirectoryName);
            var path = Path.Combine(directory, UsBootstrapLayer.ManifestFileName);
            if (!File.Exists(path)) continue;
            byte[] bytes;
            if (!TryReadBounded(path, options.MaxManifestBytes, notes, out bytes, UsProbeNoteCode.ManifestUnreadable))
            {
                // Highest-priority slot wins even when it is defective: falling through to a later
                // copy would let a shadowed manifest decide by position, which is the ordering
                // dependence §3.2 step 4 forbids.
                notes.Add(new UsProbeNote(UsProbeNoteCode.ManifestUnreadable, "Slot " + i.ToString() + " manifest could not be read; no later slot was consulted."));
                return null;
            }
            var read = UsKernelManifestReader.ReadFromBytes(bytes);
            if (!read.IsRead)
            {
                notes.Add(new UsProbeNote(read.Code == UsManifestReadCode.Malformed ? UsProbeNoteCode.ManifestMalformed : UsProbeNoteCode.ManifestUnreadable,
                    "Slot " + i.ToString() + ": " + read.Detail));
                return null;
            }
            manifestSlot = i;
            manifestDirectory = directory;
            return read.Declaration;
        }
        notes.Add(new UsProbeNote(UsProbeNoteCode.ManifestAbsent, "No " + UsBootstrapLayer.KernelDirectoryName + "/" + UsBootstrapLayer.ManifestFileName + " in any probed slot."));
        return null;
    }

    // The original monolith and the management entry have the same filename. Only the new
    // entry declares the concrete Mod and depends on Hosting. Inspect metadata without loading.
    private static bool IsManagementEntry(string path)
    {
        using var stream = File.OpenRead(path);
        using var pe = new PEReader(stream);
        var reader = pe.GetMetadataReader();
        return reader.GetString(reader.GetAssemblyDefinition().Name) == "UniversalSqueaker"
            && reader.AssemblyReferences.Select(reader.GetAssemblyReference)
                .Any(a => reader.GetString(a.Name) == "UniversalSqueaker.Hosting")
            && reader.TypeDefinitions.Select(reader.GetTypeDefinition).Any(t =>
                reader.GetString(t.Namespace) == "UniversalSqueaker" && reader.GetString(t.Name) == "UniversalSqueakerMod");
    }

    private static void ScanAssemblies(List<string> folders, out bool hasMonolith, out bool hasStandalone, List<UsProbeNote> notes)
    {
        hasMonolith = false;
        hasStandalone = false;
        for (var i = 0; i < folders.Count; i++)
        {
            var directory = Path.Combine(folders[i], UsBootstrapLayer.AssembliesDirectoryName);
            if (!Directory.Exists(directory)) continue;
            string[] files;
            try
            {
                files = Directory.GetFiles(directory, "*.dll", SearchOption.AllDirectories);
            }
            catch (Exception error)
            {
                notes.Add(new UsProbeNote(UsProbeNoteCode.AssembliesScanFailed, "Slot " + i.ToString() + " " + error.GetType().Name));
                continue;
            }
            var ordered = new List<string>(files);
            ordered.Sort(StringComparer.Ordinal);
            for (var f = 0; f < ordered.Count; f++)
            {
                var name = Path.GetFileName(ordered[f]);
                if (!string.Equals(name, UsBootstrapLayer.StandaloneAssemblyFileName, StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    if (IsManagementEntry(ordered[f])) hasStandalone = true;
                    else hasMonolith = true;
                }
                catch (Exception error)
                {
                    notes.Add(new UsProbeNote(UsProbeNoteCode.AssembliesScanFailed, error.GetType().Name));
                }
            }
        }
    }

    private static bool ReadPayloadDigests(
        string kernelDirectory,
        string coreFileName,
        string kernelFileName,
        UsProbeOptions options,
        List<UsProbeNote> notes,
        out string? coreSha256,
        out string? kernelSha256, out byte[] coreImage, out byte[] kernelImage)
    {
        coreSha256 = null;
        kernelSha256 = null;
        coreImage = Array.Empty<byte>(); kernelImage = Array.Empty<byte>();
        string? core, kernel;
        if (!ReadDigest(Path.Combine(kernelDirectory, coreFileName), options, notes, out core, out coreImage)) return false;
        if (!ReadDigest(Path.Combine(kernelDirectory, kernelFileName), options, notes, out kernel, out kernelImage)) return false;
        coreSha256 = core;
        kernelSha256 = kernel;
        return true;
    }

    private static bool ReadDigest(string path, UsProbeOptions options, List<UsProbeNote> notes, out string? digest, out byte[] bytes)
    {
        digest = null;
        if (!TryReadBounded(path, options.MaxPayloadBytes, notes, out bytes, UsProbeNoteCode.PayloadAbsent)) return false;
        using (var sha = SHA256.Create())
        {
            digest = UsBootstrapLayer.ToHexLower(sha.ComputeHash(bytes));
        }
        return digest != null && digest.Length == 64;
    }

    /// <summary>One bounded read and no reopen: the caller works on the bytes that were measured, which
    /// is the same posture §3.3 takes for the irreversible step (bind the verified bytes, never a path
    /// read a second time). A missing file yields a note and false; it never yields a zero digest that
    /// could compare equal to a declared zero.</summary>
    private static bool TryReadBounded(string path, long maxBytes, List<UsProbeNote> notes, out byte[] bytes, UsProbeNoteCode absentCode)
    {
        bytes = new byte[0];
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists)
            {
                notes.Add(new UsProbeNote(absentCode, "File is absent."));
                return false;
            }
            if (info.Length > maxBytes)
            {
                notes.Add(new UsProbeNote(UsProbeNoteCode.PayloadUnbounded, "Declared size exceeds the bounded read limit."));
                return false;
            }
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (stream.Length > maxBytes || stream.Length > int.MaxValue) return false;
                bytes = new byte[(int)stream.Length];
                int count = 0;
                while (count < bytes.Length)
                {
                    int received = stream.Read(bytes, count, bytes.Length - count);
                    if (received == 0) { bytes = Array.Empty<byte>(); return false; }
                    count += received;
                }
                if (stream.ReadByte() != -1) { bytes = Array.Empty<byte>(); return false; }
            }
            if (bytes.Length > maxBytes)
            {
                bytes = new byte[0];
                notes.Add(new UsProbeNote(UsProbeNoteCode.PayloadUnbounded, "File grew past the bounded read limit while being read."));
                return false;
            }
            return bytes.Length > 0;
        }
        catch (Exception error)
        {
            notes.Add(new UsProbeNote(absentCode, "File could not be read: " + error.GetType().Name));
            return false;
        }
    }
}