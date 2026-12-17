using System;
using System.Collections.Generic;

namespace UniversalSqueaker.Bootstrap;

/// <summary>One place to put packages and demands, and one call to elect. The discovery layer is the
/// seam a production caller actually uses: the in-process locator adds each
/// <c>LoadedModManager.RunningMods</c> entry with ITS OWN resolved <c>foldersToLoadDescendingOrder</c>
/// and <c>PackageId</c> through the internal binding entry, and an offline tool reads a directory from
/// disk through <see cref="AddOfflinePackageRoot"/>. Both then ask the same question through the same
/// code path, so an offline answer cannot disagree with the game answer by accident - while the two
/// entries stay named apart, because only the in-process one carries a decision the game actually made:
/// the offline read is a layout observation for a report and never grants a load or a binding.
///
/// The layer is a plain accumulator: it holds no process slot, registers no owner, and starts
/// nothing. The internal standalone locator owns the process slot and consumes the authenticated
/// selection. The public observation entries do not authorize that irreversible call.</summary>
public sealed class UsKernelDiscovery
{
    private readonly UsProbeOptions _options;
    private readonly List<UsPackageProbeResult> _packages = new List<UsPackageProbeResult>();
    private readonly List<UsKernelRequirement> _requirements = new List<UsKernelRequirement>();
    private readonly List<UsKernelOffer> _offers = new List<UsKernelOffer>();

    private UsKernelDiscovery(UsProbeOptions options)
    {
        _options = options;
    }

    public static UsKernelDiscovery ForTarget(UsRuntimeTarget target)
    {
        return new UsKernelDiscovery(UsProbeOptions.ForTarget(target));
    }

    /// <summary>The form a caller uses when it already knows more than the target alone: the active
    /// locator's supported protocol set, or a tighter payload bound
    /// (<see cref="UsProbeOptions.WithSupportedLocatorProtocols"/> /
    /// <see cref="UsProbeOptions.WithPayloadBound"/>).</summary>
    public static UsKernelDiscovery Using(UsProbeOptions options)
    {
        if (options == null) throw new ArgumentNullException("options");
        return new UsKernelDiscovery(options);
    }

    public UsProbeOptions Options { get { return _options; } }

    public IReadOnlyList<UsPackageProbeResult> Packages { get { return _packages; } }

    /// <summary>OFFLINE diagnosis only: probe one package directory from disk. Named for what it is,
    /// because the folder order it reads is this assembly's derivation from the package's own
    /// <c>LoadFolders.xml</c> and not a decision the game made: a content folder carrying a
    /// <c>required*/disallowed*</c> condition is skipped and recorded, and a package the player never
    /// enabled is probed exactly like one they did. What comes back is a layout observation for a
    /// report - never an admission. The runtime question is answered from the game's own ordered
    /// folders and package identity through <see cref="AddPackage"/>.</summary>
    public UsPackageProbeResult AddOfflinePackageRoot(string packageRootDirectory)
    {
        if (string.IsNullOrEmpty(packageRootDirectory)) throw new ArgumentException("A package root directory is required.", "packageRootDirectory");
        var result = UsModPackageProbe.ProbeOfflinePackageRoot(packageRootDirectory!, _options);
        Record(result);
        return result;
    }

    /// <summary>The pre-existing public entry, kept as a pure delegate to
    /// <see cref="AddOfflinePackageRoot"/> so a diagnostic caller written against it compiles and behaves
    /// unchanged: the same offline read with the same offline-only notes. New callers use the explicit
    /// name so an in-process locator cannot reach the disk guess without meaning to.</summary>
    public UsPackageProbeResult AddPackageRoot(string packageRootDirectory)
    {
        return AddOfflinePackageRoot(packageRootDirectory);
    }

    /// <summary>The in-process shape: the caller's already-resolved folder priority order
    /// (<c>mod.foldersToLoadDescendingOrder</c>, slot 0 highest) plus the game's own packageId, so the
    /// layout never overrules the identity the game used to sort mods. Nothing is derived here and no
    /// <c>LoadFolders.xml</c> is consulted: what the game resolved is exactly what gets read.</summary>
    public UsPackageProbeResult AddPackage(string packageRootDirectory, IReadOnlyList<string> foldersInPriorityOrder, string? declaredPackageId)
    {
        if (string.IsNullOrEmpty(packageRootDirectory)) throw new ArgumentException("A package root directory is required.", "packageRootDirectory");
        var result = UsModPackageProbe.ProbeContentFolders(packageRootDirectory!, foldersInPriorityOrder, declaredPackageId, _options);
        Record(result);
        return result;
    }

    internal UsPackageProbeResult AddBindingPackage(string root, IReadOnlyList<string> folders, string packageId)
    {
        var result = UsModPackageProbe.ProbeForBinding(root, folders, packageId, _options);
        Record(result);
        return result;
    }

    /// <summary>A demand that came from somewhere else than a carrier manifest: an author-facing
    /// declaration file, a host's own C# claim, or an offline tool's input set. R and O stay
    /// independent (§3.2 step 1) because a demand can be added when no carrier exists at all.</summary>
    public void AddRequirement(UsKernelRequirement requirement)
    {
        _requirements.Add(requirement);
    }

    private void Record(UsPackageProbeResult result)
    {
        _packages.Add(result);
        var requirement = result.Requirement;
        if (requirement != null) _requirements.Add(requirement.Value);
        var offer = result.Offer;
        if (offer != null) _offers.Add(offer);
    }

    /// <summary>Runs §3.2 over everything that was added. The terminal layout facts are collected here
    /// rather than passed as a flag, so a caller cannot forget them while still getting an ordering.</summary>
    public UsSelectionResult Select(UsSelectionPolicy? policy)
    {
        var legacy = new List<string>();
        var mixed = new List<string>();
        var damaged = new List<string>();
        foreach (var package in _packages)
        {
            if (package.PackageId.Length == 0) continue;
            switch (package.Classification)
            {
                case UsPackageCarrierClassification.LegacyMonolithIncompatible: legacy.Add(package.PackageId); break;
                case UsPackageCarrierClassification.MixedLegacyAndSplitIncompatible: mixed.Add(package.PackageId); break;
                case UsPackageCarrierClassification.StandaloneCarrierDamaged:
                case UsPackageCarrierClassification.EmbeddedCarrierDamaged: damaged.Add(package.PackageId); break;
                default: break;
            }
        }
        var request = new UsSelectionRequest(_options.Target, _requirements, _offers, legacy, mixed, damaged, policy);
        return UsKernelSelector.Select(request);
    }
}
