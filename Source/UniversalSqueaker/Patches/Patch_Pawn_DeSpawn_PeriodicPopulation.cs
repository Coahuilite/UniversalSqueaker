using HarmonyLib;
using Verse;

namespace UniversalSqueaker;

/// <summary>Keeps audible membership current for despawns and map transitions before the next Comp tick.</summary>
[HarmonyPatch(typeof(Pawn), nameof(Pawn.DeSpawn))]
internal static class Patch_Pawn_DeSpawn_PeriodicPopulation
{
    private static void Prefix(Pawn __instance)
    {
        __instance.TryGetComp<CompSqueaker>()?.NotifyPeriodicDespawn(__instance.MapHeld);
    }

    private static void Postfix(Pawn __instance, bool __runOriginal)
    {
        // F-06: only evict ingestion processes AFTER vanilla Pawn.DeSpawn ran and the Pawn is confirmed
        // despawned (if another mod's Prefix returned false to cancel DeSpawn, ingestion stays untouched).
        if (!__runOriginal || __instance.Spawned) return;
        var recipients = UsIngestionObservation.DetachPawnExiting(__instance);
        UsIngestionObservation.NotifyDetachedRecipients(recipients);
    }
}
