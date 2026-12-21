using HarmonyLib;
using Verse;

namespace UniversalSqueaker;

[HarmonyPatch(typeof(Game), nameof(Game.DeinitAndRemoveMap))]
internal static class Patch_Map_Deinit_PeriodicPopulation
{
    private static void Prefix(Game __instance, Map map, out System.Action? __state)
    {
        __state = map != null && ReferenceEquals(Current.Game, __instance) && __instance.Maps.Contains(map)
            ? SqueakerRuntime.CaptureMapDeparture(__instance, map) : null;
    }

    private static void Postfix(Game __instance, Map map, bool __runOriginal, System.Action? __state)
    {
        if (!__runOriginal || __state == null || __instance.Maps.Contains(map)) return;
        if (UnityData.IsInMainThread) __state();
        else LongEventHandler.ExecuteWhenFinished(__state);
    }
}
