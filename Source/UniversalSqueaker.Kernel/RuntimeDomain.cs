using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UniversalSqueaker.Authoring;
using Verse;

namespace UniversalSqueaker;

/// <summary>One product's declarations and active snapshot. Native identities and the game clock
/// are shared, but each adapter, request and sample retains the same domain until release.</summary>
internal sealed partial class RuntimeDomain
{
    internal string Id { get; }
    internal DefinitionCatalog Catalog { get; } = new(720, 216, fullDevCandidate: true);
    internal NativePackInputs NativePacks { get; }
    internal AudioInputBuilder Inputs => NativePacks.Inputs;
    internal BehaviorSourceDirectory BehaviorSources => Catalog.BehaviorSources;
    internal Kernel.AudioCatalog Audio { get; private set; } = Kernel.AudioCatalog.Empty;
    internal long AudioRevision { get; private set; }
    internal BehaviorConfiguration Configuration { get; private set; } = null!;
    internal FloatRange Distance { get; private set; }
    internal bool Ready => Configuration != null;
    private readonly HashSet<string> selections = new(StringComparer.Ordinal);
    private readonly HashSet<BehaviorDomain> sourceDomains = new();
    private readonly HashSet<string> sources = new(StringComparer.Ordinal);
    private readonly HashSet<string> races = new(StringComparer.Ordinal);
    private readonly HashSet<Def> objects = new();
    private readonly Dictionary<string, string> notifications = new(StringComparer.Ordinal);
    private BehaviorDomain[] targets = Array.Empty<BehaviorDomain>();

    internal RuntimeDomain(string id)
    {
        Id = id;
        NativePacks = new NativePackInputs(Catalog);
    }

    internal void Publish(BehaviorConfiguration next, FloatRange distance)
    {
        bool stopping = Ready && Configuration.SystemEnabled && !next.SystemEnabled;
        Configuration = next;
        Distance = distance;
        if (!stopping) return;
        // Late grains must not regain volume when the product is enabled again.
        // Retain the sessions and their cooldowns. Only new requests get a new binding.
        UsInstanceOutput.ReleaseDomain(this);
        SqueakerRuntime.ReviewDisabledDomain(this);
    }

    internal void RegisterNotification(string package, NotificationContract contract)
    {
        if (Catalog.DeclareNotification(contract)) notifications.Add(contract.ActionId, package);
    }

    internal void RegisterSource(BehaviorSource source, UsResponsePolicy policy)
    {
        foreach (var row in source.Contributions)
        {
            if (!row.Values.CheckSharedCooldown.HasValue || Catalog.FindAction(row.Action) is not { } action) continue;
            string invalid = Responses.BehaviorContract.InvalidSharedCooldown(action, row.Values, policy);
            if (invalid == "" && source.Domain.Family is "Thing" or "WorldObject"
                && !action.RequiredFacts.Any(Catalog.IsNotificationFact))
                invalid = "SharedCooldownCheckRequiresSimulation";
            if (invalid == "") continue;
            Catalog.AddIssue(source.Id + ":" + row.Action + ":" + invalid, source.Id, invalid,
                detail: "Remove checkSharedCooldown", action: row.Action);
            return;
        }
        Catalog.AddBehaviorSource(source, source.Id);
        sources.Add(source.Id);
        sourceDomains.Add(source.Domain);
    }

    internal bool RebuildAudioInputs(bool reload)
    {
        if (!NativePacks.RebuildAudioInputs(reload)) return false;
        description = null;
        RefreshAudio();
        return true;
    }

    internal void Complete()
    {
        targets = Inputs.Packs.Select(p => p.Domain).Distinct().ToArray();
        foreach (var p in Inputs.Packs) selections.Add(p.SelectionKey);
        BindTargets();
        NativePacks.PublishDiagnostics();
        Catalog.Publish();
        RefreshAudio();
    }

    internal void BindTargets()
    {
        objects.Clear();
        foreach (var target in targets)
        {
            if (target.Family == "Pawn") races.Add(target.Target);
            else if (target.Family == "Thing" && DefDatabase<ThingDef>.GetNamedSilentFail(target.Target) is { } thing)
                objects.Add(thing);
            else if (target.Family == "WorldObject" && DefDatabase<WorldObjectDef>.GetNamedSilentFail(target.Target) is { } world)
                objects.Add(world);
        }
    }

    internal void RefreshAudio()
    {
        Audio = new Kernel.AudioCatalog(Inputs.Entries);
        AudioRevision++;
    }

    internal bool OwnsPack(string key) => selections.Contains(key);
    internal bool OwnsSource(string id) => sources.Contains(id);
    internal bool OwnsAction(string id) => Catalog.HasAction(id);
    internal bool OwnsNotification(string package, string action)
        => notifications.TryGetValue(action, out var source) && source == package;
    internal bool OwnsTarget(string family, string ns, string target, string child)
        => targets.Any(d => d.Family == family && d.Namespace == ns && d.Target == target
            && (child == "" || d.Child == "" || child == d.Child));
    internal bool Accepts(Pawn pawn) => Ready && races.Contains(pawn.def.defName);
    internal bool Accepts(Def def) => Ready && objects.Contains(def);
}

public static partial class SqueakerRuntime
{
    internal static RuntimeDomain[] Domains { get; private set; } = Array.Empty<RuntimeDomain>();
    private static readonly Dictionary<string, RuntimeDomain> products = new(StringComparer.Ordinal);

    // Keep declarations, original C# contracts, frozen routes and active
    // configuration. Only the native resources behind those inputs changed.
    internal static void RebindNativeObjects()
    {
        ApplyPendingMainThreadLifecycle();
        UsInstanceOutput.ReleaseEndedGame();
        if (sessions.Count != 0) throw new InvalidOperationException("ActiveResponseSessions");
        UsAudioBindings.Rebind();
        foreach (var domain in Domains) domain.BindTargets();
        RebuildNativeAudio(reload: true);
    }

    internal static void RetryPendingAudio()
    {
        if (!UnityData.IsInMainThread || !UsAudioBindings.RetryPending()) return;
        if (!RebuildNativeAudio(reload: false)) return;
        SqueakXenotypeCatalog.Refresh();
        GameRuntime.PublishDefinitions();
    }

    private static bool RebuildNativeAudio(bool reload)
    {
        bool changed = false;
        foreach (var domain in Domains) changed |= domain.RebuildAudioInputs(reload);
        if (!changed && !reload) return false;
        var admitted = Domains.SelectMany(r => r.Inputs.Packs).ToArray();
        if (reload) IndexNativeObjects(admitted);
        VoicePackDirectory.RefreshWithAdmissions(Domains.SelectMany(r => r.Inputs.Entries).ToArray(), admitted);
        RefreshAudio();
        return true;
    }

    private static void InitializeProductDomains()
    {
        products.Clear();
        var routes = KernelComposition.FreezeRoutes().ToArray();
        Domains = routes.Select(r => r.Recipient).Distinct(StringComparer.Ordinal)
            .OrderBy(x => x, StringComparer.Ordinal).Select(id => new RuntimeDomain(id)).ToArray();
        foreach (var route in routes)
            products.Add(route.Source, Domains.Single(d => d.Id == route.Recipient));
    }
    internal static string[] Members(RuntimeDomain recipient) => products.Where(item => item.Value == recipient)
        .Select(item => item.Key).OrderBy(x => x, StringComparer.Ordinal).ToArray();
    internal static RuntimeDomain? DomainFor(string id) => products.TryGetValue(id, out var domain) ? domain : null;
    internal static bool Contributes(Def def, RuntimeDomain recipient)
    {
        string id = UsPackageIdentity.Of(def.modContentPack);
        return products.TryGetValue(id, out var current) ? current == recipient
            : !KernelComposition.IsHost(id) && recipient.Id == KernelComposition.PackageId;
    }
    private static RuntimeDomain? Contribution(string id)
    {
        if (id == "" || !KernelComposition.AdmitsContent(id)) return null;
        if (products.TryGetValue(id, out var domain)) return domain;
        // A host with an unusable configuration must never silently become public content.
        if (KernelComposition.IsHost(id) || DomainFor(KernelComposition.PackageId) is not { Id: KernelComposition.PackageId } shared) return null;
        products.Add(id, shared);
        return shared;
    }

    internal static void ReviewDisabledDomain(RuntimeDomain domain)
    {
        // End callbacks may remove an owner or even unload the map.
        foreach (var session in sessions.Values.Where(x => ReferenceEquals(x.Runtime, domain) && x.HasOwnedSlot).ToArray())
            session.Maintain(true);
    }
}
