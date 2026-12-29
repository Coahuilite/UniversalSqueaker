using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using Verse;

namespace UniversalSqueaker.Hosting;

// A package may be an author, a host, a carrier, or a combination. Only an authenticated
// host call changes Attached. Supplying bytes grants no call or content privileges.
internal sealed class BootstrapContext : IBootstrapContext
{
    private sealed class Package(ModContentPack mod, int slot)
    {
        internal volatile ModContentPack Mod = mod;
        internal readonly int Slot = slot;
        internal bool Duplicate;
        internal FrameworkManifest.Identity Manifest;
        internal volatile bool Attached;
        internal volatile string? Rejection;

        internal bool Running()
        {
            var running = LoadedModManager.RunningModsListForReading;
            return Slot < running.Count && ReferenceEquals(running[Slot], Mod) || running.Contains(Mod);
        }
    }

    private readonly Dictionary<string, Package> packages = new(StringComparer.Ordinal);
    private readonly Dictionary<Assembly, string?> owners = new();
    private readonly Dictionary<string, ModContentPack> compatible = new(StringComparer.Ordinal);
    private string? failure;

    public IReadOnlyDictionary<string, ModContentPack> Hosts { get; }
    internal IFrameworkService? Service { get; set; }
    internal string? Failure => Volatile.Read(ref failure);
    internal string Carrier { get; private set; } = "";
    internal string Version { get; private set; } = "";
    internal string FrameworkDigest { get; private set; } = "";
    internal string BootstrapCarrier { get; } = "";
    internal string BootstrapDigest { get; } = "";

    internal static string Id(ModContentPack mod) => Canonical(UsPackageIdentity.Of(mod));
    private static string Canonical(string id) => id.Trim().ToLowerInvariant();

    internal BootstrapContext(ModContentPack[] mods)
    {
        Hosts = new ReadOnlyDictionary<string, ModContentPack>(compatible);
        var bootstrap = typeof(UsHost).Assembly;
        BootstrapDigest = FrameworkManifest.FileDigest(bootstrap.Location);
        for (int slot = 0; slot < mods.Length; slot++)
        {
            var mod = mods[slot];
            string id = Id(mod);
            if (!packages.TryAdd(id, new Package(mod, slot))) packages[id].Duplicate = true;
            foreach (var assembly in mod.assemblies.loadedAssemblies)
            {
                if (assembly == bootstrap)
                {
                    if (BootstrapCarrier.Length == 0) BootstrapCarrier = id;
                    continue;
                }
                if (owners.TryGetValue(assembly, out var previous) && previous != id) owners[assembly] = null;
                else owners[assembly] = id;
            }
        }
    }

    public string? OwnerOf(Assembly caller) =>
        owners.TryGetValue(caller, out var id) && !string.IsNullOrEmpty(id) && !packages[id].Duplicate &&
        packages[id].Mod.assemblies.loadedAssemblies.Contains(caller) ? id : null;

    public bool Active(string packageId) => Failure == null &&
        packages.TryGetValue(Canonical(packageId), out var package) && package.Attached && package.Running();

    public bool AdmitsContent(string packageId) => Failure == null && !string.IsNullOrEmpty(packageId) &&
        packages.TryGetValue(Canonical(packageId), out var package) && !package.Duplicate &&
        package.Rejection == null && (!package.Manifest.Present || package.Attached) && package.Running();

    // Plain XML can contribute without a host. Code needs an actual accepted binding.
    public bool Admits(Assembly caller) => OwnerOf(caller) is string id && Active(id);
    public void Emit(int level, string text) => SqueakLogSink.Emit(level, text);

    internal FrameworkImage? Elect(ModContentPack trigger, FrameworkManifest first,
        IReadOnlyDictionary<string, string> earlierRejections)
    {
        var demands = new Dictionary<string, Requirement>(StringComparer.Ordinal);
        var verified = new List<FrameworkImage>();
        foreach (var (id, package) in packages.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            if (id.Length == 0 || package.Duplicate)
            {
                Reject(id, package, "AmbiguousPackageId");
                continue;
            }
            var manifest = ReferenceEquals(package.Mod, trigger) ? first : FrameworkManifest.Read(package.Mod, id);
            package.Manifest = manifest.Verified;
            if (manifest.Offer != null) verified.Add(manifest.Offer);
            if (earlierRejections.TryGetValue(id, out string? reason))
            {
                package.Rejection = reason;
                continue;
            }
            if (!manifest.Present) continue;
            if (manifest.Demand == null)
            {
                if (manifest.DemandFailure.Length != 0) Reject(id, package, manifest.DemandFailure);
                continue;
            }
            UsLocatorEntry.Report(0, $"package={id} range={manifest.Demand}");
            if (!package.Mod.assemblies.loadedAssemblies.Any(a => OwnerOf(a) == id && HasHostEntry(a)))
                Reject(id, package, "MissingClientAssembly");
            else demands.Add(id, manifest.Demand);
        }

        var winner = FrameworkElection.Choose(verified, demands);
        foreach (var (id, demand) in demands)
        {
            if (winner == null) Reject(id, packages[id], "NoValidCandidate");
            else if (!demand.Allows(winner.Version)) Reject(id, packages[id], "IncompatibleRange" + demand);
            else compatible.Add(id, packages[id].Mod);
        }
        if (winner != null)
        {
            Carrier = winner.PackageId;
            Version = winner.Version.ToString();
            FrameworkDigest = winner.Digest;
            UsLocatorEntry.Report(0, $"selected={Version} carrier={Carrier} sha256={winner.Digest} " +
                $"admitted={string.Join(",", compatible.Keys)}");
        }
        return winner;
    }

    // LanguageDatabase replaces every ModContentPack but keeps the Mod instances.
    // Renew the exact installation as a unit. Never re-elect, attach new callers,
    // recover rejected packages or accept a Workshop alias for a different install.
    internal bool RestoreRunningPackages()
    {
        var running = LoadedModManager.RunningModsListForReading.ToArray();
        if (Failure != null || running.Length != packages.Count) return false;
        foreach (var (id, package) in packages)
        {
            var previous = package.Mod;
            var next = running[package.Slot];
            if (package.Duplicate || Id(next) != id || next.PackageId != previous.PackageId ||
                next.PackageIdPlayerFacing != previous.PackageIdPlayerFacing || next.RootDir != previous.RootDir ||
                !next.foldersToLoadDescendingOrder.SequenceEqual(previous.foldersToLoadDescendingOrder) ||
                !next.assemblies.loadedAssemblies.SequenceEqual(previous.assemblies.loadedAssemblies, ReferenceEqualityComparer.Instance) ||
                FrameworkManifest.Read(next, id).Verified != package.Manifest)
                return false;
        }
        if (!running.SequenceEqual(LoadedModManager.RunningModsListForReading, ReferenceEqualityComparer.Instance)) return false;
        foreach (var (id, package) in packages)
        {
            package.Mod = running[package.Slot];
            if (compatible.ContainsKey(id)) compatible[id] = package.Mod;
        }
        return true;
    }

    internal static bool ReferencesBootstrap(Assembly assembly)
    {
        var identity = typeof(UsHost).Assembly.FullName;
        return assembly.GetReferencedAssemblies().Any(a => a.FullName == identity);
    }

    // Verse has registered assemblies before it starts creating Mods. Count later constructors
    // too, but never combine a Mod in one DLL with an unrelated helper's Bootstrap reference.
    internal static bool HasHostEntry(Assembly assembly)
    {
        static bool Unavailable(Exception error) => error is TypeLoadException or FileNotFoundException
            or FileLoadException or BadImageFormatException or NotSupportedException;
        Type?[] types;
        try
        {
            if (!ReferencesBootstrap(assembly)) return false;
            types = assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException error) { types = error.Types; }
        catch (Exception error) when (Unavailable(error)) { return false; }
        foreach (var type in types)
        {
            try
            {
                if (type is { IsAbstract: false, ContainsGenericParameters: false } && type.IsSubclassOf(typeof(Mod))
                    && type.GetConstructor(new[] { typeof(ModContentPack) }) != null) return true;
            }
            catch (Exception error) when (Unavailable(error) || error is AmbiguousMatchException)
            {
                // A broken optional type is not evidence against other entries in this assembly.
            }
        }
        return false;
    }

    internal string Register(ModContentPack mod, Assembly caller)
    {
        string id = Id(mod);
        if (OwnerOf(caller) != id || !ReferenceEquals(packages[id].Mod, mod) || !packages[id].Running())
            return "HostNotDiscovered";
        var package = packages[id];
        if (package.Rejection != null) return package.Rejection;
        if (!compatible.ContainsKey(id))
        {
            Reject(id, package, "MissingRequirement");
            return "MissingRequirement";
        }
        if (!package.Attached)
        {
            package.Attached = true;
            UsLocatorEntry.Report(0, $"attached={id} caller={caller.GetName().Name}");
        }
        return "";
    }

    private static void Reject(string id, Package package, string reason)
    {
        package.Rejection = reason;
        UsLocatorEntry.Report(1, $"rejected={id} reason={reason}");
        UsLocatorEntry.Warn(id, reason);
    }

    public void Fail(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason)) reason = "FrameworkFailure";
        if (Interlocked.CompareExchange(ref failure, reason, null) != null) return;
        DiscoveryRuntime.Ready = false;
        DiscoveryRuntime.Kernel = null;
        DiscoveryRuntime.Failure = reason;
        UsLocatorEntry.Report(1, "stopped=" + reason);
        UsLocatorEntry.Warn(compatible.Keys, reason);
    }
}
