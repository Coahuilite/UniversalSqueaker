using System;
using System.Collections.Generic;

namespace UniversalSqueaker.Bootstrap;

/// <summary>One place to put packages and demands, and one call to elect. The discovery layer is the
/// seam a production caller actually uses: the in-process locator adds each
/// <c>LoadedModManager.RunningMods</c> entry with ITS OWN resolved <c>foldersToLoadDescendingOrder</c>
/// and <c>PackageId</c>, and an offline tool adds package roots from disk. Both then ask the same
/// question through the same code path, so an offline answer cannot disagree with the game answer by
/// accident.
///
/// The layer is a plain accumulator: it holds no process slot, registers no owner, runs no election
/// barrier and starts nothing. §2.1's frozen locator protocol (the <c>AppDomain</c> process-owner slot,
/// <c>UsLocatorEntry.ExecuteElection</c> and the single <c>SqueakLogSink.Emit</c>) is a later slice, and
/// this type intentionally cannot be mistaken for it: nothing here is reachable from a Mod constructor
/// or a load-stage hook in the current product.</summary>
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

    /// <summary>Probes one real package directory and records what it contributed.</summary>
    public UsPackageProbeResult AddPackageRoot(string packageRootDirectory)
    {
        if (string.IsNullOrEmpty(packageRootDirectory)) throw new ArgumentException("A package root directory is required.", "packageRootDirectory");
        var result = UsModPackageProbe.ProbePackageRoot(packageRootDirectory!, _options);
        Record(result);
        return result;
    }

    /// <summary>The in-process shape: the caller's already-resolved folder priority order plus the
    /// game's own packageId, so the layout never overrules the identity the game used to sort mods.</summary>
    public UsPackageProbeResult AddPackage(string packageRootDirectory, IReadOnlyList<string> foldersInPriorityOrder, string? declaredPackageId)
    {
        if (string.IsNullOrEmpty(packageRootDirectory)) throw new ArgumentException("A package root directory is required.", "packageRootDirectory");
        var result = UsModPackageProbe.ProbeContentFolders(packageRootDirectory!, foldersInPriorityOrder, declaredPackageId, _options);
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
