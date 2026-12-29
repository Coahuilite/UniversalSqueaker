using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UniversalSqueaker.Authoring;
using UniversalSqueaker.Kernel;
using UniversalSqueaker.Responses;
using Verse;
using Verse.Sound;

namespace UniversalSqueaker;

/// <summary>A lookup slot lives in one Game. The number only locates a slot: its occupant must
/// still be the same object. Pawn uses the Thing number space, not a parallel registry.</summary>
internal readonly struct NativeSubject
{
    internal readonly Thing? Thing;
    internal readonly WorldObject? World;
    internal readonly (bool World, int Id) Slot;
    internal NativeSubject(Thing thing) { Thing = thing; World = null; Slot = (false, thing.thingIDNumber); }
    internal NativeSubject(WorldObject world) { World = world; Thing = null; Slot = (true, world.ID); }

    internal object Instance => (object?)Thing ?? World!;
    internal Def Definition => (Def?)Thing?.def ?? World!.def;
    internal string SubjectKey => Thing != null ? SqueakerNotifications.SubjectKey(Thing) : SqueakerNotifications.WorldObjectKey(World!);
    // Spawned and Map on their own only validate a map index. In a replacement
    // game the same index may name a new map. Check the actual native holder.
    internal bool Present => Thing != null
        ? !Thing.Destroyed && Thing.SpawnedParentOrMe is { } root && root.Map is { Disposed: false } map
            && map.spawnedThings?.Contains(root) == true
        : !World!.Destroyed && Find.World != null && World.Spawned;
    // Match SoundDefHelper.CorrectContextNow. A map may render the world as a background,
    // and switching to the planet need not clear Find.CurrentMap.
    internal bool VisibleSurface => Present && Current.ProgramState == ProgramState.Playing
        && (Thing != null ? Thing.MapHeld == Find.CurrentMap && WorldRendererUtility.DrawingMap
            : WorldRendererUtility.WorldSelected);
    internal bool InView => VisibleSurface && (Thing == null || Find.CameraDriver.CurrentViewRect.ExpandedBy(10).Contains(Thing.PositionHeld));

    // Use the actual Thing as maker. TargetInfo resolves MapHeld and PositionHeld, so moving the
    // item to a new carrier changes its anchor without transferring the response to the carrier.
    // WorldSelector itself uses camera feedback. A world tile is not a map cell.
    internal bool TryAnchor(SoundDef sound, out SoundInfo info, out SqueakSoundPlayability reason)
    {
        info = default;
        var availability = SqueakSoundAvailabilityCache.Resolve(sound);
        if (availability.State != SqueakSoundAvailabilityState.Available)
        {
            reason = availability.State == SqueakSoundAvailabilityState.Failed
                ? SqueakSoundPlayability.Failed : SqueakSoundPlayability.NoAudio;
            return false;
        }
        reason = SqueakSoundPlayability.UnsafeSoundContext;
        if (!InView) return false;
        var maintenance = sound.sustain ? MaintenanceType.PerTick : MaintenanceType.None;
        if (Thing != null)
        {
            if (sound.context != SoundContext.MapOnly || availability.Context != SqueakSoundContextKind.InMapOnly) return false;
            info = SoundInfo.InMap(new TargetInfo(Thing), maintenance);
        }
        else
        {
            if (sound.context is not (SoundContext.WorldOnly or SoundContext.Any)
                || availability.Context != SqueakSoundContextKind.CameraOnly) return false;
            info = SoundInfo.OnCamera(maintenance);
        }
        reason = SqueakSoundPlayability.Playable;
        return true;
    }
}

/// <summary>Event-driven objects need neither a Pawn comp nor a change to their native ticker.</summary>
internal sealed class ObjectResponseAdapter : NativeResponseAdapter, ISoundGate
{
    internal readonly NativeSubject Subject;
    private readonly Def definition;
    private readonly BehaviorDomain domain;
    internal ObjectResponseAdapter(NativeSubject subject, BehaviorDomain domain, DefinitionCatalog catalog,
        UsResponsePolicy policy, ResponseSession session, RuntimeDomain runtime)
        : base(subject.Instance, subject.Slot.Id, catalog, policy, session, runtime)
    {
        Subject = subject;
        definition = subject.Definition;
        this.domain = domain;
    }

    internal bool Present => Subject.Present && ReferenceEquals(Subject.Definition, definition);
    internal override string NativeLabel => definition.defName;
    internal override bool OnMap(Map map) => ReferenceEquals(Subject.Thing?.MapHeld, map);
    internal override bool OnCurrentSurface => Subject.VisibleSurface;
    internal override bool InView => Subject.InView;
    internal override bool MatchesCurrentDomain(PlaybackRequest request) => Present
        && request.Audio.SourceDomain == domain.Identity
        && domain.Identity.MatchesResponse(request.Family, request.TargetNamespace, request.Domain, request.ChildDomain);

    internal override bool PrepareSource(SoundDef sound, out SoundInfo info, out SqueakSoundPlayability playability)
        => Subject.TryAnchor(sound, out info, out playability);
    public bool Playable(string key, SelectionContext context)
        => context.Domain == domain.Identity && UsAudioBindings.Resolve(key) is { } sound
           && (!sound.sustain || context.Sustained) && Subject.TryAnchor(sound, out _, out _);

    internal override ResponseFrame Capture(BehaviorConfiguration accepted, string? eventKey, string eventFact,
        bool activeCommand, string? registeredAction, UsIngestionObservation.Result? result,
        bool declaredNotification, InteractionOpportunity? interaction, bool captureEvidence)
    {
        // A missing ability is not a false observation. Only selection and the exact notification
        // supplied by this call have a native value. Author facts use the actual instance key.
        var values = new Dictionary<string, Truth>(StringComparer.Ordinal)
        {
            [UsSelectObservation.FactKey] = interaction.HasValue ? Truth.True : Truth.False
        };
        if (declaredNotification) values[eventFact] = Truth.True;
        var frame = new ResponseFrame
        {
            Subject = owner.Subject, Domain = domain, Tick = Find.TickManager.TicksGame,
            EventFact = eventFact, Interaction = interaction, ActionFilter = registeredAction,
            SubjectRole = interaction.HasValue ? "SelectedSubject" : "Subject",
            Eligible = InView && accepted.SystemEnabled, HasVocalOrgans = false,
            Facts = catalog.Capture(owner.Subject, values), SoundGate = this
        };
        foreach (string key in catalog.FactKeys)
            if (SqueakerRuntime.ObjectFactAvailable(catalog, domain.Family, key)) frame.AvailableFacts.Add(key);
        return frame;
    }
}

public static partial class SqueakerRuntime
{
    private static readonly Dictionary<(RuntimeDomain Runtime, bool World, int Id), NativeResponseAdapter> sessions = new();
    private static readonly Dictionary<Def, BehaviorDomain> objectDomains = new();
    // Only objects that have actually received an event. No scene traversal or global comp.
    private static readonly HashSet<ObjectResponseAdapter> maintained = new();

    private static void IndexNativeObjects(IEnumerable<AudioInputBuilder.AdmittedVoicePack> packs)
    {
        objectDomains.Clear();
        foreach (var pack in packs)
        {
            var domain = pack.Domain;
            Def? definition = domain.Family switch
            {
                "WorldObject" => DefDatabase<WorldObjectDef>.GetNamedSilentFail(domain.Target),
                "Thing" => DefDatabase<ThingDef>.GetNamedSilentFail(domain.Target),
                _ => null
            };
            if (definition != null) objectDomains[definition] = domain;
        }
    }

    internal static bool ObjectFactAvailable(string family, string key)
        => DomainFor(KernelComposition.PackageId) is { } runtime && ObjectFactAvailable(runtime.Catalog, family, key);

    internal static bool ObjectFactAvailable(DefinitionCatalog definitions, string family, string key)
        => key == UsSelectObservation.FactKey
            ? family == "WorldObject" ? WorldSelection.Ready : UsSelectObservation.Ready
            : definitions.HasProviderFact(key);

    private static NativeResponseAdapter? FindNativeSession(RuntimeDomain runtime, NativeSubject subject, bool create)
    {
        if (!UnityData.IsInMainThread || resetting) return null;
        if (!InCurrentGame)
        {
            if (!create) return null;
            ApplyPendingMainThreadLifecycle();
            if (!InCurrentGame) return null;
        }
        // Keep existing owners reachable for maintenance and release after eligibility changes.
        if (create && !(subject.Thing is Pawn target ? runtime.Accepts(target) : runtime.Accepts(subject.Definition)))
            return null;
        var key = (runtime, subject.Slot.World, subject.Slot.Id);
        if (sessions.TryGetValue(key, out var existing))
            return existing.Owns(subject.Instance) ? existing : null;
        if (!create || CurrentPolicy is not { } policy || !subject.Present) return null;
        NativeResponseAdapter adapter;
        if (subject.Thing is Pawn pawn)
        {
            if (!pawn.Spawned || pawn.Destroyed || CompSqueaker.For(pawn) == null) return null;
            adapter = new PawnResponseAdapter(pawn, runtime.Catalog, policy,
                StartSession(subject.SubjectKey, subject.Slot.Id, policy), runtime);
        }
        else
        {
            if (subject.Slot.Id < 0 || !objectDomains.TryGetValue(subject.Definition, out var domain)) return null;
            var item = new ObjectResponseAdapter(subject, domain, runtime.Catalog, policy,
                StartSession(subject.SubjectKey, subject.Slot.Id, policy), runtime);
            maintained.Add(item);
            adapter = item;
        }
        lock (sessions) sessions.Add(key, adapter);
        return adapter;
    }

    internal static void Selected(NativeSubject subject, long operation)
    {
        if (!UnityData.IsInMainThread || !KernelComposition.Published || !objectDomains.ContainsKey(subject.Definition)) return;
        var fact = UsSelectObservation.FactKey;
        // All eligible products observe one native operation and the same monotonic timestamp.
        var interaction = UsInteractionObservation.Accepted(fact, operation);
        foreach (var runtime in Domains)
        {
            if (!runtime.Ready || !runtime.Configuration.SystemEnabled) continue;
            var plans = runtime.Catalog.Candidates(false, fact);
            if (plans.Length != 0 && FindNativeSession(runtime, subject, true) is ObjectResponseAdapter item && item.Present)
                item.Tick(CoreActions.Select, interaction: interaction, eventInput: (fact, plans));
        }
    }

    internal static bool NotifyObject(string packageId, NativeSubject subject, string action)
    {
        if (!UnityData.IsInMainThread || !KernelComposition.Published || string.IsNullOrEmpty(action)) return false;
        if (DomainFor(packageId) is not { } runtime || !runtime.OwnsNotification(packageId, action)
            || !runtime.Catalog.TryGetNotificationFact(action, out var fact)) return false;
        var plans = runtime.Catalog.Candidates(false, fact);
        if (plans.Length == 0 || FindNativeSession(runtime, subject, true) is not { } session
            || session is ObjectResponseAdapter { Present: false })
            return false;
        session.Tick(action, evidence: "DeclaredNotification:" + action, declaredNotification: true, eventInput: (fact, plans));
        return true;
    }

    internal static void Departed(NativeSubject subject)
    {
        // Detach every matching owner before a native End callback can re-enter the registry.
        List<ObjectResponseAdapter>? exiting = null;
        foreach (var runtime in Domains)
        {
            if (FindNativeSession(runtime, subject, false) is not ObjectResponseAdapter item || item.Present) continue;
            lock (sessions) sessions.Remove((runtime, subject.Slot.World, subject.Slot.Id));
            maintained.Remove(item);
            (exiting ??= new()).Add(item);
        }
        if (exiting != null)
            foreach (var item in exiting) item.Release();
    }

    internal static void MaintainObjects()
    {
        if (maintained.Count == 0 || resetting || !InCurrentGame || !UnityData.IsInMainThread) return;
        // DeSpawn also occurs while moving an item into a holder. Observe the settled state,
        // not the prefix. A callback can remove its object while authorization is being checked.
        foreach (var item in maintained.ToArray())
        {
            if (!InCurrentGame || !maintained.Contains(item)) continue;
            if (!item.Present) Departed(item.Subject);
            // A native end still leaves an owned slot for the adapter to observe and detach.
            else if (item.HasOwnedSlot) item.Maintain();
        }
    }
}
