using System;
#if US_RW17
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
using System.Security.Cryptography;
using UniversalSqueaker.Bootstrap;
using Verse;
#endif

namespace UniversalSqueaker;

internal static class OptionalSettingsPage
{
    internal static Type? Resolve(string root)
    {
#if US_RW17
        if (!DiscoveryRuntime.Ready) return null;
        try { return ResolvePaired(root); }
        catch (Exception error)
        {
            UsLocatorEntry.Report(1, "SettingsPageUnavailable:" + error.GetBaseException().GetType().Name + ":Resolve");
        }
#endif
        return null;
    }

#if US_RW17
    private const string Adapter = "UniversalSqueaker.UI.Icespar";
    private static Assembly? loaded;

    // The carrier must already belong to the active mod. Do not search the disk for it,
    // resolve by simple name alone, or load it ourselves to make the full page available.
    private static Type? ResolvePaired(string root)
    {
        var shell = typeof(OptionalSettingsPage).Assembly;
        var stamps = shell.GetCustomAttributes<AssemblyMetadataAttribute>();
        string Stamp(string key) => stamps.SingleOrDefault(a => a.Key == key)?.Value ?? "";
        if (!Guid.TryParse(Stamp("US.IcesparCoreMvid"), out var coreId) ||
            !Guid.TryParse(Stamp("US.IcesparHostMvid"), out var hostId) ||
            !Guid.TryParse(Stamp("US.TrustedUiMvid"), out var adapterId)) return null;

        var mod = LoadedModManager.RunningMods.SingleOrDefault(m =>
            string.Equals(m.PackageId, "projectcalcite.core", StringComparison.OrdinalIgnoreCase));
        if (mod == null) return null;
        var contracts = typeof(IUsSettingsPage).Assembly;
        var active = AppDomain.CurrentDomain.GetAssemblies();
        AssemblyName Provider(string name, Guid id)
        {
            var assembly = mod.assemblies.loadedAssemblies.Single(a => a.GetName().Name == name);
            if (assembly.ManifestModule.ModuleVersionId != id ||
                !ReferenceEquals(active.Single(a => a.GetName().Name == name), assembly))
                throw new InvalidOperationException("UnpairedSettingsProvider");
            return assembly.GetName();
        }
        var core = Provider("ProjectCalcite.Core", coreId);
        var host = Provider("ProjectCalcite.RimWorld", hostId);
        if (!ReferenceEquals(active.Single(a => a.GetName().Name == contracts.GetName().Name), contracts)
            || contracts.ManifestModule.ModuleVersionId.ToString() != OfficialPair.ContractsMvid
            || !ReferenceEquals(active.SingleOrDefault(a => a.GetName().Name == Adapter), loaded))
            throw new InvalidOperationException("UnpairedSettingsProvider");

        if (loaded == null)
        {
            // Inspect and load from the same open file. No UI types enter RimWorld discovery.
            string path = Path.Combine(root, "1.7", "UsUI", Adapter + ".dll");
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (Convert.ToHexStringLower(SHA256.HashData(file)) != Stamp("US.TrustedUi"))
                throw new BadImageFormatException("SettingsAdapterMismatch");
            file.Position = 0;
            using (var pe = new PEReader(file, PEStreamOptions.LeaveOpen))
            {
                var metadata = pe.GetMetadataReader();
                var identity = metadata.GetAssemblyDefinition();
                bool RefersTo(AssemblyName required) => metadata.AssemblyReferences
                    .Select(metadata.GetAssemblyReference).Any(r =>
                        metadata.GetString(r.Name) == required.Name && r.Version == required.Version);
                if (metadata.GetString(identity.Name) != Adapter || identity.Version != shell.GetName().Version ||
                    metadata.GetGuid(metadata.GetModuleDefinition().Mvid) != adapterId ||
                    !RefersTo(contracts.GetName()) || !RefersTo(core) || !RefersTo(host))
                    throw new BadImageFormatException("SettingsAdapterMismatch");
            }
            file.Position = 0;
            loaded = AssemblyLoadContext.Default.LoadFromStream(file);
        }
        if (loaded.ManifestModule.ModuleVersionId != adapterId) throw new BadImageFormatException("SettingsAdapterMismatch");
        var type = loaded.GetType(Adapter + ".SettingsPage", throwOnError: true)!;
        if (!typeof(IUsSettingsPage).IsAssignableFrom(type)) throw new InvalidCastException("SettingsContractMismatch");
        return type;
    }
#endif
}
