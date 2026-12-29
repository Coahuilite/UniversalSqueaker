using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace UniversalSqueaker;

/// <summary>Shared map membership. Each domain counts its own audible Pawns at bounded cadence.</summary>
internal static class SqueakPeriodicPopulation
{
    private const int MovementRefreshTicks = 30;
    private static readonly Dictionary<Map, HashSet<CompSqueaker>> MembersByMap = new();
    private static Game? ownerGame;
    private static long membershipRevision;

    private sealed class Population
    {
        internal Map? Map;
        internal int LastMaintenanceTick = int.MinValue;
        internal long MembershipRevision;
        internal Snapshot Value = EmptySnapshot;
#if US_SPLIT_KERNEL
        internal BehaviorConfiguration? Configuration;
#endif
    }

    internal readonly struct Snapshot
    {
        internal readonly int CandidateCount, AudibleCount, Tick;
        internal readonly CellRect View;
        internal readonly Vector3 Listener;
        internal readonly float MaximumDistance, Scale;
        internal readonly bool Stale;
        internal Snapshot(int candidateCount, int audibleCount, int tick, CellRect view, Vector3 listener, float maximumDistance, bool stale = false)
        {
            CandidateCount = Math.Max(0, candidateCount); AudibleCount = Math.Max(0, audibleCount); Tick = tick;
            View = view; Listener = listener; MaximumDistance = Math.Max(0f, maximumDistance);
            Scale = Math.Max(1f, AudibleCount / 10f); Stale = stale;
        }
        internal Snapshot AsStale() => new(CandidateCount, AudibleCount, Tick, View, Listener, MaximumDistance, true);
    }

    internal static readonly Snapshot EmptySnapshot = new(0, 0, int.MinValue, default, default, 0f, true);
#if US_SPLIT_KERNEL
    private static readonly Dictionary<RuntimeDomain, Population> populations = new(System.Collections.Generic.ReferenceEqualityComparer.Instance);
    internal static void ReleaseDomain(RuntimeDomain runtime) => populations.Remove(runtime);
#else
    private static Population shared = new();
#endif

    /// <summary>Explicit maintenance boundary. Never call this from a read-only diagnostic getter.</summary>
    private static void EnsureOwner()
    {
        Game? game = Current.Game;
        if (game != null && SqueakerRuntime.HasEnded(game)) game = null;
        if (ReferenceEquals(ownerGame, game)) return;
        ResetOwner(game);
    }

    internal static void ReleaseEndedGame()
    {
#if US_SPLIT_KERNEL
        UsInstanceOutput.ReleaseEndedGame();
#endif
        if (ownerGame != null && (SqueakerRuntime.HasEnded(ownerGame) || !ReferenceEquals(ownerGame, Current.Game)))
            ResetOwner(null);
    }

    private static void ResetOwner(Game? game)
    {
        ownerGame = game;
        MembersByMap.Clear();
        membershipRevision = 0;
#if US_SPLIT_KERNEL
        populations.Clear();
#else
        shared = new();
#endif
    }

    internal static void Register(CompSqueaker squeaker, Map? map)
    {
        EnsureOwner();
        if (map == null) return;
        if (ownerGame == null || map.Disposed || map.spawnedThings?.Contains(squeaker.RegisteredPawn) != true) return;
        if (!MembersByMap.TryGetValue(map, out HashSet<CompSqueaker>? members)) MembersByMap[map] = members = new();
        if (members.Add(squeaker)) membershipRevision++;
    }

    internal static void Unregister(CompSqueaker squeaker, Map? map)
    {
        EnsureOwner();
        if (map != null && MembersByMap.TryGetValue(map, out HashSet<CompSqueaker>? members) && members.Remove(squeaker))
        {
            if (members.Count == 0) MembersByMap.Remove(map);
            membershipRevision++;
        }
    }

#if !US_SPLIT_KERNEL
    internal static void NotifyDistanceChanged() { EnsureOwner(); membershipRevision++; }
#endif

    internal static void RemoveMap(Map? map)
    {
        EnsureOwner();
        if (map == null) return;
        if (MembersByMap.Remove(map)) membershipRevision++;
#if US_SPLIT_KERNEL
        foreach (var population in populations.Values)
            if (ReferenceEquals(population.Map, map)) population.Map = null;
#else
        if (ReferenceEquals(shared.Map, map)) shared = new();
#endif
    }

    /// <summary>Batch spawns invalidate membership without forcing repeated scans within one tick.</summary>
#if US_SPLIT_KERNEL
    internal static Snapshot Maintain(RuntimeDomain runtime)
#else
    internal static Snapshot Maintain(FloatRange audibleDistance)
#endif
    {
        EnsureOwner();
        if (ownerGame == null) return EmptySnapshot;
        Map? map = Find.CurrentMap;
        if (map == null) return EmptySnapshot;
        int now = Find.TickManager.TicksGame;
#if US_SPLIT_KERNEL
        if (!populations.TryGetValue(runtime, out var population))
            populations.Add(runtime, population = new Population());
        var configuration = runtime.Configuration;
        var audibleDistance = runtime.Distance;
        bool changed = !ReferenceEquals(population.Configuration, configuration)
            || population.Value.MaximumDistance != audibleDistance.TrueMax;
#else
        var population = shared;
        bool changed = false;
#endif
        if (!changed && population.LastMaintenanceTick == now && population.Map == map) return population.Value;
        population.LastMaintenanceTick = now;
        CellRect view = Find.CameraDriver.CurrentViewRect.ExpandedBy(10);
        Vector3 listener = ListenerPosition(Find.CameraDriver);
        float maximumDistance = Math.Max(0f, audibleDistance.TrueMax);
        var last = population.Value;
        if (!changed && population.Map == map && population.MembershipRevision == membershipRevision
            && SameRect(last.View, view) && DistanceSquared(last.Listener, listener) <= .0001f
            && Math.Abs(last.MaximumDistance - maximumDistance) <= .001f && now - last.Tick < MovementRefreshTicks)
            return last;

        int count = 0, candidates = 0;
        float limitSquared = maximumDistance * maximumDistance;
        if (MembersByMap.TryGetValue(map, out HashSet<CompSqueaker>? members))
        {
            foreach (CompSqueaker squeaker in members)
            {
                Pawn pawn = squeaker.RegisteredPawn;
                if (!pawn.Spawned || pawn.MapHeld != map || !view.Contains(pawn.Position)) continue;
#if US_SPLIT_KERNEL
                if (!configuration.SystemEnabled || !runtime.Accepts(pawn)) continue;
#endif
                candidates++;
                if (DistanceSquared(pawn.DrawPos, listener) <= limitSquared) count++;
            }
        }
        population.Map = map;
        population.MembershipRevision = membershipRevision;
#if US_SPLIT_KERNEL
        population.Configuration = configuration;
#endif
        return population.Value = new Snapshot(candidates, count, now, view, listener, maximumDistance);
    }

    /// <summary>Pure read: never resets ownership, rebuilds, iterates membership, or initializes state.</summary>
#if US_SPLIT_KERNEL
    internal static Snapshot GetSnapshot(RuntimeDomain runtime)
#else
    internal static Snapshot GetSnapshot()
#endif
    {
        Game? game = Current.Game;
        if (game == null || !ReferenceEquals(ownerGame, game) || SqueakerRuntime.HasEnded(game)) return EmptySnapshot;
#if US_SPLIT_KERNEL
        if (!populations.TryGetValue(runtime, out var population)) return EmptySnapshot;
#else
        var population = shared;
#endif
        if (population.Map == null || population.Map != Find.CurrentMap) return EmptySnapshot;
        var last = population.Value;
#if US_SPLIT_KERNEL
        if (!ReferenceEquals(population.Configuration, runtime.Configuration)
            || last.MaximumDistance != runtime.Distance.TrueMax) return last.AsStale();
#endif
        return population.MembershipRevision != membershipRevision || Find.TickManager.TicksGame - last.Tick >= MovementRefreshTicks
            ? last.AsStale() : last;
    }

    // Read the same three coordinates Verse uses for CurrentViewRect. MapPosition drops height and rounds to cells.
    [System.Runtime.CompilerServices.UnsafeAccessor(System.Runtime.CompilerServices.UnsafeAccessorKind.Method, Name = "get_CurrentRealPosition")]
    private static extern Vector3 ListenerPosition(CameraDriver driver);

    private static float DistanceSquared(Vector3 a, Vector3 b)
    {
        float x = a.x - b.x, y = a.y - b.y, z = a.z - b.z;
        return x * x + y * y + z * z;
    }

    private static bool SameRect(CellRect a, CellRect b) => a.minX == b.minX && a.minZ == b.minZ && a.Width == b.Width && a.Height == b.Height;
}
