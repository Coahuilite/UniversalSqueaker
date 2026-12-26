using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Verse;

namespace UniversalSqueaker.Hosting;

/// <summary>Call from the owning Mod constructor. All enabled packages participate in the same
/// election, including packages whose constructors have not run yet.</summary>
public static class UsHost
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static UsHostBinding Attach(ModContentPack content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return UsLocatorEntry.Attach(content, Assembly.GetCallingAssembly());
    }
}

/// <summary>Live readback. Attachment can finish before definitions and native audio are ready.
/// Settings receipts refer only to this package’s writer, never to another manager’s file.</summary>
public sealed class UsHostBinding
{
    private readonly HostAuthority? authority;
    private readonly string rejection;
    internal UsHostBinding(string packageId, string rejection, HostAuthority? authority = null)
    {
        PackageId = packageId;
        this.rejection = rejection;
        this.authority = authority;
    }

    internal void RegisterManagementCleanup(Action cleanup)
    {
        if (IsManaged && PackageId == UsBootstrapLayer.OfficialStandalonePackageId)
            authority!.ReleaseManagement = cleanup;
    }

    public string PackageId { get; }
    public string CarrierPackageId => authority?.Carrier ?? "";
    public bool IsAccepted => authority?.Active == true;
    public bool IsReady => IsAccepted && authority!.Ready() && authority.ReadSettings(PackageId).Writable;
    public bool IsManaged => IsAccepted && PackageId == UsBootstrapLayer.OfficialStandalonePackageId
        && authority!.Manager != null;
    public string Failure
    {
        get
        {
            if (authority == null) return rejection;
            if (authority.Active && authority.Ready())
            {
                var local = authority.ReadSettings(PackageId);
                if (!local.Writable) return local.Failure;
            }
            return authority.Failure();
        }
    }
    public bool CanWriteSettings => IsReady;
    public bool SavePending => IsReady && authority!.ReadSettings(PackageId).Pending;
    public bool PublicationPending => IsReady && authority!.ReadSettings(PackageId).PublicationPending;
    public long PhysicalSaveCount => IsReady ? authority!.ReadSettings(PackageId).Writes : 0;
    public string SaveFailure => IsReady ? authority!.ReadSettings(PackageId).Failure : Failure;
}

// Built once from actual game discoveries. Never walk the mod roster on a notification.
internal sealed class HostAuthority
{
    private readonly HashSet<string> refused;
    private readonly Dictionary<Assembly, string?> owners = new();
    private readonly Dictionary<string, int> slots = new(StringComparer.Ordinal);
    internal readonly Dictionary<string, ModContentPack> Hosts = new(StringComparer.Ordinal);
    internal readonly string Carrier;
    internal ModContentPack? Manager { get; private set; }
    internal bool Active { get; private set; } = true;
    internal Func<bool> Ready = null!;
    internal Func<string> Failure = null!;
    internal Func<string, (bool Writable, bool Pending, bool PublicationPending, long Writes, string Failure)> ReadSettings = null!;

    internal HostAuthority(UsSelectionResult selection, IReadOnlyList<UsPackageProbeResult> packages,
        ModContentPack[] mods, Assembly[] active)
    {
        Carrier = selection.Candidate!.PackageId;
        refused = new HashSet<string>(selection.IncompatibleClientPackageIds, StringComparer.Ordinal);
        var clients = new HashSet<string>(StringComparer.Ordinal);
        foreach (var fact in packages)
        {
            if (fact.Notes.Any(n => n.Code == UsProbeNoteCode.RequirementRejected)) refused.Add(fact.PackageId);
            if (fact.Requirement.HasValue) clients.Add(fact.PackageId);
        }
        for (int index = 0; index < mods.Length; index++)
        {
            var mod = mods[index];
            string id = UsBootstrapLayer.NormalizePackageId(UsPackageIdentity.Of(mod));
            foreach (var assembly in mod.assemblies.loadedAssemblies)
            {
                if (owners.TryGetValue(assembly, out var previous) && previous != id) owners[assembly] = null;
                else owners[assembly] = id;
            }
            if (clients.Contains(id) && !refused.Contains(id) && Hosts.TryAdd(id, mod)) slots.Add(id, index);
        }
        foreach (string id in refused.OrderBy(x => x, StringComparer.Ordinal))
            UsLocatorEntry.Report(1, "IncompatibleClient:" + id);

        // A compatible official client may manage a kernel supplied by another package.
        // Verify the actual loaded entry and its owner independently of all carrier offers.
        if (!Hosts.TryGetValue(UsBootstrapLayer.OfficialStandalonePackageId, out var manager)) return;
        var entry = active.SingleOrDefault(a => a.GetName().Name == "UniversalSqueaker");
        if (entry == null || entry.GetName().Version?.ToString() != OfficialPair.Release
            || Owner(entry) != UsBootstrapLayer.OfficialStandalonePackageId
            || !manager.assemblies.loadedAssemblies.Contains(entry)
            || !entry.GetReferencedAssemblies().Any(a => a.Name == "UniversalSqueaker.Hosting")
            || entry.GetType("UniversalSqueaker.UniversalSqueakerMod")?.IsSubclassOf(typeof(Mod)) != true) return;
        Manager = manager;
    }

    internal string? Owner(Assembly caller) => owners.TryGetValue(caller, out var id) ? id : null;
    internal bool AcceptsPackage(string id) => Active && !refused.Contains(UsBootstrapLayer.NormalizePackageId(id));
    internal bool AcceptsCaller(Assembly caller) => Active && Owner(caller) is string id && !refused.Contains(id);
    internal bool OwnsSettings(string id)
    {
        if (!Active || !Hosts.TryGetValue(id, out var host)) return false;
        if (id == UsBootstrapLayer.OfficialStandalonePackageId && !ReferenceEquals(host, Manager))
            return false;
        // A teardown or roster replacement invalidates an outstanding write even when a new
        // package reuses the same folder and packageId. The normal path is a single slot lookup.
        var running = LoadedModManager.RunningModsListForReading;
        int index = slots[id];
        return (index < running.Count && ReferenceEquals(running[index], host)) || running.Contains(host);
    }
    internal void DeclineManagement()
    {
        Manager = null;
        try { ReleaseManagement?.Invoke(); }
        catch (Exception error) { UsLocatorEntry.Report(2, "ManagementUnpatchFailed:" + error.GetType().Name); }
        ReleaseManagement = null;
    }
    internal Action? ReleaseManagement;
    internal void Stop()
    {
        if (!Active) return;
        Active = false;
        DeclineManagement();
    }
}
