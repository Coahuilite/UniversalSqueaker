using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
using System.Security.Cryptography;
using UniversalSqueaker.Hosting;
using Verse;

namespace UniversalSqueaker;

internal static class OptionalSettingsPage
{
    internal static Type? Resolve(string root)
    {
        if (DiscoveryRuntime.Ready) return ResolveAdapter(root);
        return null;
    }

    private const string Adapter = "UniversalSqueaker.UI.Icespar";
    private const string Provider = "coahuilite.icespar";
    private const string AdapterStamp = "US.TrustedUiMvid";
    private static Assembly? loaded;

    // Menu tooltips must not load a page or inspect the file system. The packer
    // stamps the entry only when it includes the matching optional adapter.
    private static readonly bool bundled = typeof(OptionalSettingsPage).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>().Any(a => a.Key == AdapterStamp && Guid.TryParse(a.Value, out _));
    internal static bool ShowShortcuts => bundled && ModsConfig.IsActive(Provider);

    // The carrier must already belong to the active mod. Do not search the disk for it,
    // resolve by simple name alone, or load it ourselves to make the full page available.
    private static Type? ResolveAdapter(string root)
    {
        var shell = typeof(OptionalSettingsPage).Assembly;
        var stamps = shell.GetCustomAttributes<AssemblyMetadataAttribute>();
        string Stamp(string key) => stamps.SingleOrDefault(a => a.Key == key)?.Value ?? "";
        if (!Guid.TryParse(Stamp(AdapterStamp), out var adapterId)) return null;

        var providers = LoadedModManager.RunningMods.Where(m =>
            string.Equals(UsPackageIdentity.Of(m), Provider, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (providers.Length == 0) return null;
        var contracts = typeof(IUsRuntimeQueries).Assembly;
        var active = AppDomain.CurrentDomain.GetAssemblies();
        // Check ownership and ambiguity, not the SDK build. The CLR binds the adapter's
        // public API calls to the installed provider when the page opens.
        bool OwnsUniqueAssembly(string name)
        {
            var matches = active.Where(a => a.GetName().Name == name).ToArray();
            var owned = providers[0].assemblies.loadedAssemblies.Where(a => a.GetName().Name == name).ToArray();
            return matches.Length == 1 && owned.Length == 1 && ReferenceEquals(matches[0], owned[0]);
        }
        if (providers.Length != 1 || !OwnsUniqueAssembly("Icespar.Core") || !OwnsUniqueAssembly("Icespar.RimWorld"))
            throw new InvalidOperationException("IcesparProviderConflict");
        if (!ReferenceEquals(active.Single(a => a.GetName().Name == shell.GetName().Name), shell)
            || !ReferenceEquals(active.Single(a => a.GetName().Name == contracts.GetName().Name), contracts)
            || contracts.ManifestModule.ModuleVersionId.ToString() != OfficialPair.AuthoringMvid
            || !ReferenceEquals(active.SingleOrDefault(a => a.GetName().Name == Adapter), loaded))
            throw new InvalidOperationException("UnpairedSettingsProvider");

        if (loaded == null)
        {
            // Inspect and load from the same open file. No UI types enter RimWorld discovery.
            string path = Path.Combine(root, OfficialPair.Target.GameVersionFolder, "UsUI", Adapter + ".dll");
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (Convert.ToHexStringLower(SHA256.HashData(file)) != Stamp("US.TrustedUi"))
                throw new BadImageFormatException("SettingsAdapterMismatch");
            file.Position = 0;
            using (var pe = new PEReader(file, PEStreamOptions.LeaveOpen))
            {
                var metadata = pe.GetMetadataReader();
                var identity = metadata.GetAssemblyDefinition();
                bool RefersTo(string name, Version? version = null) => metadata.AssemblyReferences
                    .Select(metadata.GetAssemblyReference).Any(r =>
                        metadata.GetString(r.Name) == name && (version == null || r.Version == version));
                var contract = contracts.GetName();
                if (metadata.GetString(identity.Name) != Adapter || identity.Version != shell.GetName().Version ||
                    metadata.GetGuid(metadata.GetModuleDefinition().Mvid) != adapterId ||
                    !RefersTo(contract.Name!, contract.Version) || !RefersTo("Icespar.Core") || !RefersTo("Icespar.RimWorld"))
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
}
