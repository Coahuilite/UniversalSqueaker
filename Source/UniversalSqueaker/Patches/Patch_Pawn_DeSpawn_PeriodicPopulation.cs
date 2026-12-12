using HarmonyLib;
using Verse;

namespace UniversalSqueaker;

/// <summary>Keeps audible membership current for despawns and map transitions before the next Comp tick.</summary>
[HarmonyPatch(typeof(Pawn), nameof(Pawn.DeSpawn))]
internal static class Patch_Pawn_DeSpawn_PeriodicPopulation
{
    private readonly struct Departure
    {
        internal readonly Game? Game;
        internal readonly Map? Map;
        internal readonly CompSqueaker? Comp;

        internal Departure(Pawn pawn)
        {
            Game = Current.Game;
            Map = pawn.MapHeld;
            Comp = CompSqueaker.For(pawn);
        }
    }

    // A later prefix can veto the call. Keep only this invocation's pre-exit references.
    private static void Prefix(Pawn __instance, out Departure __state)
        => __state = __instance.Spawned ? new Departure(__instance) : default;

    private static void Postfix(Pawn __instance, bool __runOriginal, Departure __state)
    {
        if (!__runOriginal || __instance.Spawned || __state.Map == null
            || !ReferenceEquals(__state.Game, Current.Game)) return;

        // A feeder need not own a comp. Detach before ending audio can re-enter native code.
        var recipients = UsIngestionObservation.DetachPawnExiting(__instance);
        __state.Comp?.NotifyPeriodicDespawn(__state.Map);
        UsIngestionObservation.NotifyDetachedRecipients(recipients);
    }
}
