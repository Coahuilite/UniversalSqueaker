using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.IO;
using System.Security.Cryptography;
using Verse;
using System.Runtime.Loader;

namespace UniversalSqueaker.Hosting;

// The packaging entry verifies the actual fixed PE shape before embedding this catalogue. Runtime
// compares the exact entire image digest against that immutable catalogue, not a candidate manifest.
// An unsealed development bootstrap has empty entries and cannot authorize any image.
internal static class OfficialPair
{
    private static string Stamp(string name) => typeof(OfficialPair).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .SingleOrDefault(x => x.Key == name)?.Value ?? "";
    internal static readonly string Release = Stamp("US.TrustedRelease");
    internal static readonly UsApiEpoch Epoch = UsApiEpoch.TryParse(Stamp("US.ApiEpoch"), out var epoch) ? epoch : default;
    internal static readonly string Core = Stamp("US.TrustedCore");
    internal static readonly string Kernel = Stamp("US.TrustedKernel");
    internal static readonly string CoreMvid = Stamp("US.TrustedCoreMvid");
    internal static readonly string KernelMvid = Stamp("US.TrustedKernelMvid");
    internal static readonly string AuthoringMvid = Stamp("US.TrustedAuthoringMvid");
    internal static UsRuntimeTarget Target => UsRuntimeTarget.RimWorld17;

    internal static bool Accepts(UsKernelOffer offer, string coreFile, string kernelFile) =>
        Core.Length == 64 && Kernel.Length == 64 && offer.Target.Equals(Target)
        && offer.ApiEpoch.Equals(Epoch) && offer.KernelVersion.ToString() == Release
        && offer.LocatorProtocol == 1
        && coreFile == "UniversalSqueaker.Core.dll" && kernelFile == "UniversalSqueaker.Kernel.dll"
        && offer.ReadCoreSha256 == Core && offer.ReadKernelSha256 == Kernel;

    internal static Assembly VerifyDiscovery(Assembly[] active, ModContentPack[] mods,
        IReadOnlyList<UsPackageProbeResult> packages)
    {
        var hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var hosting = Verify("Hosting");
        var authoring = Verify("Authoring");
        var shell = Verify("RimWorld");

        // LoadFrom may return an earlier image. Check the effective files that Verse offered
        // to the loader, including copies from carriers whose private payload lost the election.
        for (int i = 0; i < mods.Length; i++)
        {
            var mod = mods[i];
            var loaded = mod.assemblies.loadedAssemblies;
            if (packages[i].ManifestPrioritySlot < 0 && !loaded.Contains(hosting)
                && !loaded.Contains(authoring) && !loaded.Contains(shell)) continue;
            foreach (var item in ModContentPack.GetAllFilesForModPreserveOrder(mod, "Assemblies/",
                         ext => ext.Equals(".dll", StringComparison.OrdinalIgnoreCase)))
            {
                var file = item.Item2;
                if (hashes.TryGetValue(file.Name, out var expected) && Digest(file.FullName) != expected)
                    throw new InvalidOperationException("DiscoveryBuildConflict:" + packages[i].PackageId + ":" + file.Name);
            }
        }
        return authoring;

        Assembly Verify(string component)
        {
            var name = "UniversalSqueaker." + component;
            var stamp = "US.Trusted" + component;
            bool isLocator = component == "Hosting";
            var matches = active.Where(a => a.GetName().Name == name).ToArray();
            if (matches.Length != 1) throw new InvalidOperationException(component + "IdentityMismatch");
            var assembly = matches[0];
            if ((isLocator ? assembly != typeof(OfficialPair).Assembly
                    : assembly.ManifestModule.ModuleVersionId.ToString() != Stamp(stamp + "Mvid"))
                || AssemblyLoadContext.GetLoadContext(assembly) != AssemblyLoadContext.Default
                || !mods.Any(m => m.assemblies.loadedAssemblies.Contains(assembly)) || string.IsNullOrEmpty(assembly.Location))
                throw new InvalidOperationException(component + "IdentityMismatch");
            var digest = Digest(assembly.Location);
            if (!isLocator && digest != Stamp(stamp))
                throw new InvalidOperationException(component + "DigestMismatch");
            hashes.Add(name + ".dll", digest);
            return assembly;
        }

        static string Digest(string path)
        {
            using var stream = File.OpenRead(path);
            return Convert.ToHexStringLower(SHA256.HashData(stream));
        }
    }
}

internal static class SqueakLogSink
{
    internal static void Emit(int level, string text)
    {
        if (level == 1) Log.Warning(text);
        else if (level == 2) Log.Error(text);
        else Log.Message(text);
    }
}

internal static class UsLocatorEntry
{
    private const string SlotKey = "UniversalSqueaker.Hosting.ProcessOwner";
    private const BindingFlags InternalStatic = BindingFlags.Static | BindingFlags.NonPublic;
    private static HostAuthority? current;
    private static string failure = "AttachInProgress";

    internal static UsHostBinding Attach(ModContentPack content, Assembly caller)
    {
        string id = UsBootstrapLayer.NormalizePackageId(content.PackageId);
        if (!content.assemblies.loadedAssemblies.Contains(caller) || !LoadedModManager.RunningModsListForReading.Contains(content))
            return new UsHostBinding(id, "HostNotDiscovered");
        lock (string.Intern(SlotKey))
        {
            // A failed, reentrant or second-context call can never bind the runner-up.
            if (AppDomain.CurrentDomain.GetData(SlotKey) == null)
            {
                AppDomain.CurrentDomain.SetData(SlotKey, typeof(UsLocatorEntry).Assembly);
                try { current = Bind(); }
                catch (Exception error)
                {
                    var cause = error.InnerException ?? error;
                    failure = "KernelBindingFailed:" + cause.GetType().Name;
                    if (cause is InvalidOperationException) failure += ":" + cause.Message;
                    Report(2, failure);
                }
            }
            if (current == null) return new UsHostBinding(id, failure);
            if (!current.Hosts.TryGetValue(id, out var host) || !ReferenceEquals(host, content) || current.Owner(caller) != id)
                return new UsHostBinding(id, "HostNotAdmitted");
            return new UsHostBinding(id, "", current);
        }
    }

    private static HostAuthority Bind()
    {
        var mods = LoadedModManager.RunningMods.ToArray();
        var discovery = UsKernelDiscovery.Using(UsProbeOptions.ForTarget(OfficialPair.Target).WithSupportedLocatorProtocols(new[] { 1 }));
        foreach (var mod in mods)
        {
            var fact = discovery.AddBindingPackage(mod.RootDir, mod.foldersToLoadDescendingOrder, mod.PackageId);
            foreach (var note in fact.Notes)
                if (note.Code is UsProbeNoteCode.OfferRejected or UsProbeNoteCode.RequirementRejected
                    or UsProbeNoteCode.ManifestMalformed or UsProbeNoteCode.ManifestUnreadable or UsProbeNoteCode.LocatorProtocolUnsupported)
                    Report(1, fact.PackageId + " " + note.Code + (note.Detail.StartsWith("OfficialPairRejected:", StringComparison.Ordinal)
                        ? " " + note.Detail : ""));
        }
        var selection = discovery.Select(UsSelectionPolicy.Production);
        var offer = selection.Candidate;
        if (!selection.HasSingleCandidate || offer == null)
            throw new InvalidOperationException("NoValidCarrier:" + selection.Status);
        var active = AppDomain.CurrentDomain.GetAssemblies();
        if (active.Any(a => a.GetName().Name is "UniversalSqueaker.Core" or "UniversalSqueaker.Kernel"
                or "UniversalSqueaker.Bootstrap" or "UniversalSqueaker.Standalone"))
            throw new InvalidOperationException("BindFailedConflict");
        var authoring = OfficialPair.VerifyDiscovery(active, mods, discovery.Packages);
        var authority = new HostAuthority(selection, discovery.Packages, mods, active);
        if (authority.Hosts.Count == 0) throw new InvalidOperationException("NoCompatibleHost");
        if (active.SingleOrDefault(a => a.GetName().Name == "0Harmony")?.GetType("HarmonyLib.Harmony") == null)
            throw new InvalidOperationException("HarmonyUnavailable");

        Assembly core = Load(offer.CoreImage!);
        Assembly kernel = Load(offer.KernelImage!);
        if (core.ManifestModule.ModuleVersionId.ToString() != OfficialPair.CoreMvid
            || kernel.ManifestModule.ModuleVersionId.ToString() != OfficialPair.KernelMvid)
            throw new InvalidOperationException("BindFailedIdentity");
        var composition = kernel.GetType("UniversalSqueaker.KernelComposition", true)!;
        var method = composition.GetMethod("Attach", InternalStatic, null,
            new[] { typeof(Assembly), typeof(Assembly), typeof(Action<int, string>) }, null);
        if (method == null || method.ReturnType != authoring.GetType("UniversalSqueaker.INativeKernel", true))
            throw new InvalidOperationException("AttachSignatureMismatch");

        var runtime = authoring.GetType("UniversalSqueaker.DiscoveryRuntime", true)!;
        var packages = runtime.GetField("AcceptsPackage", InternalStatic)!;
        var callers = runtime.GetField("AcceptsCaller", InternalStatic)!;
        authority.Ready = runtime.GetProperty("Ready", InternalStatic)!.GetMethod!.CreateDelegate<Func<bool>>();
        authority.Failure = runtime.GetProperty("Failure", InternalStatic)!.GetMethod!.CreateDelegate<Func<string>>();
        authority.ReadSettings = composition.GetMethod("ReadSettings", InternalStatic)!
            .CreateDelegate<Func<string, (bool, bool, bool, long, string)>>();
        var configure = composition.GetMethod("ConfigureHosts", InternalStatic)!
            .CreateDelegate<Action<IReadOnlyDictionary<string, ModContentPack>, Func<Assembly, string?>, Func<string, bool>, Action, Action>>();
        try
        {
            packages.SetValue(null, (Func<string, bool>)authority.AcceptsPackage);
            callers.SetValue(null, (Func<Assembly, bool>)authority.AcceptsCaller);
            configure(authority.Hosts, authority.Owner, authority.OwnsSettings, authority.DeclineManagement, authority.Stop);
            object? service = method.Invoke(null, new object[] { core, authoring, (Action<int, string>)SqueakLogSink.Emit });
            if (service == null || !ReferenceEquals(service.GetType().Assembly, kernel))
                throw new InvalidOperationException("AttachServiceIdentityMismatch");
        }
        catch
        {
            authority.Stop();
            packages.SetValue(null, null);
            callers.SetValue(null, null);
            throw;
        }
        Report(0, "AttachCompleted:" + offer.PackageId + ":" + offer.KernelVersion);
        return authority;
    }

    private static Assembly Load(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, false);
        return AssemblyLoadContext.Default.LoadFromStream(stream);
    }

    internal static void Report(int level, string text)
    {
        try { SqueakLogSink.Emit(level, "usdiag US Hosting: " + text); }
        catch (Exception) { /* Optional diagnostic sink cannot determine binding or readiness. */ }
    }
}
