using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.IO;
using System.Security.Cryptography;
using Verse;
#if US_RW17
using System.Runtime.Loader;
#endif

namespace UniversalSqueaker.Bootstrap;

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
    internal static readonly string ContractsMvid = Stamp("US.TrustedContractsMvid");
    internal static readonly string Contracts = Stamp("US.TrustedContracts");
    internal static UsRuntimeTarget Target =>
#if US_RW17
        UsRuntimeTarget.RimWorld17;
#else
        UsRuntimeTarget.RimWorld16;
#endif

    internal static bool Accepts(UsKernelOffer offer, string coreFile, string kernelFile) =>
        Core.Length == 64 && Kernel.Length == 64 && offer.Target.Equals(Target)
        && offer.ApiEpoch.Equals(Epoch) && offer.KernelVersion.ToString() == Release
        && offer.LocatorProtocol == 1
        && coreFile == "UniversalSqueaker.Core.dll" && kernelFile == "UniversalSqueaker.Kernel.dll"
        && offer.ReadCoreSha256 == Core && offer.ReadKernelSha256 == Kernel;

    internal static bool IsOfficialContract(Assembly assembly)
    {
        if (Contracts.Length != 64 || assembly.ManifestModule.ModuleVersionId.ToString() != ContractsMvid
            || string.IsNullOrEmpty(assembly.Location)) return false;
        using var stream = new FileStream(assembly.Location, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var sha = SHA256.Create();
        return UsBootstrapLayer.ToHexLower(sha.ComputeHash(stream)) == Contracts;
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
    private const string SlotKey = "UniversalSqueaker.Bootstrap.ProcessOwner.V1";

    // Native Mod construction runs after the game has scanned active Assemblies. One process slot
    // owns the irreversible pass, and a reentrant call cannot overwrite the outer result.
    internal static string AttachStandalone(ModContentPack content, string handle)
    {
        lock (string.Intern(SlotKey))
        {
            if (AppDomain.CurrentDomain.GetData(SlotKey) is IDictionary<string, object> existing)
                return (int)existing["State"] == 1 ? "AttachInProgress" : (string)existing["Result"];
            var slot = new Dictionary<string, object> { ["State"] = 1, ["Result"] = "AttachInProgress" };
            AppDomain.CurrentDomain.SetData(SlotKey, slot);
            try
            {
                var discovery = UsKernelDiscovery.Using(UsProbeOptions.ForTarget(OfficialPair.Target).WithSupportedLocatorProtocols(new[] { 1 }));
                var epoch = OfficialPair.Epoch;
                if (!UsKernelRequirement.TryCreate(content.PackageId, epoch, epoch.Floor, epoch.Ceiling, out var requirement, out _))
                    throw new InvalidOperationException("StandaloneControllerIncompatible");
                discovery.AddRequirement(requirement);
                foreach (var mod in LoadedModManager.RunningMods)
                {
                    var fact = discovery.AddBindingPackage(mod.RootDir, mod.foldersToLoadDescendingOrder, mod.PackageId);
                    if (fact.Offer == null && fact.Notes.Any(n => n.Code == UsProbeNoteCode.OfferRejected))
                        Report(1, fact.PackageId + " " + string.Join("; ", fact.Notes.Select(n => n.ToString())));
                }
                var selection = discovery.Select(UsSelectionPolicy.Production);
                var offer = selection.Candidate;
                if (!selection.HasSingleCandidate || offer == null)
                    throw new InvalidOperationException("NoValidCarrier:" + selection.Status);
                if (!UsKernelCompatibility.Accept(requirement, offer, OfficialPair.Target))
                    throw new InvalidOperationException("StandaloneControllerIncompatible");

                var existingAssemblies = AppDomain.CurrentDomain.GetAssemblies();
                var contract = existingAssemblies.Single(x => x.GetName().Name == offer.ApiEpoch.ContractsAssemblyName);
                if (!OfficialPair.IsOfficialContract(contract))
                    throw new InvalidOperationException("ContractIdentityMismatch");
                if (existingAssemblies.Any(x => x.GetName().Name == "UniversalSqueaker.Core" || x.GetName().Name == "UniversalSqueaker.Kernel"))
                    throw new InvalidOperationException("BindFailedConflict");
                var harmony = existingAssemblies.SingleOrDefault(x => x.GetName().Name == "0Harmony");
                if (harmony == null || harmony.GetType("HarmonyLib.Harmony", false) == null)
                    throw new InvalidOperationException("HarmonyUnavailable");

                Assembly core = Load(offer.CoreImage!);
                Assembly kernel = Load(offer.KernelImage!);
                if (core.ManifestModule.ModuleVersionId.ToString() != OfficialPair.CoreMvid
                    || kernel.ManifestModule.ModuleVersionId.ToString() != OfficialPair.KernelMvid)
                    throw new InvalidOperationException("BindFailedIdentity");
                var method = kernel.GetType("UniversalSqueaker.KernelComposition", true)!
                    .GetMethod("Attach", BindingFlags.Static | BindingFlags.NonPublic, null,
                        new[] { typeof(string), typeof(string), typeof(Assembly), typeof(Assembly), typeof(Action<int, string>) }, null);
                if (method == null || method.ReturnType != contract.GetType("UniversalSqueaker.INativeKernel", true))
                    throw new InvalidOperationException("AttachSignatureMismatch");
                object? service = method.Invoke(null, new object[] { content.FolderName, handle, core, contract, (Action<int, string>)SqueakLogSink.Emit });
                if (service == null || !ReferenceEquals(service.GetType().Assembly, kernel))
                    throw new InvalidOperationException("AttachServiceIdentityMismatch");
                slot["State"] = 2; slot["Result"] = "";
                slot["Core"] = core; slot["Kernel"] = kernel; slot["Contracts"] = contract;
                Report(0, "AttachCompleted:" + offer.PackageId + ":" + offer.KernelVersion);
            }
            catch (Exception error)
            {
                slot["State"] = 3;
                slot["Result"] = "KernelBindingFailed:" + error.GetType().Name + ":" + (error.InnerException ?? error).Message;
                Report(2, (string)slot["Result"]);
            }
            return (string)slot["Result"];
        }
    }

    private static Assembly Load(byte[] bytes)
    {
#if US_RW17
        using var stream = new MemoryStream(bytes, false);
        return AssemblyLoadContext.Default.LoadFromStream(stream);
#else
        return Assembly.Load(bytes);
#endif
    }

    internal static void Report(int level, string text)
    {
        try { SqueakLogSink.Emit(level, "usdiag US Bootstrap: " + text); }
        catch (Exception) { /* Optional diagnostic sink cannot determine binding or readiness. */ }
    }
}
