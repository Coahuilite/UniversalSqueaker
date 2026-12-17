using HarmonyLib;
using RimWorld;
using Verse;

namespace UniversalSqueaker;

/// <summary>
/// Redirects the stock RimWorld mod-settings dialog to US's full-screen custom window whenever the
/// selected mod is Universal Squeaker. Both <c>Page_ModsConfig</c> and <c>Dialog_Options</c> open
/// <c>Dialog_ModSettings</c>; intercepting <see cref="WindowStack.Add"/> covers every entry point.
/// </summary>
[HarmonyPatch(typeof(WindowStack), nameof(WindowStack.Add))]
internal static class Patch_RedirectModSettingsWindow
{
    private static bool Prefix(Window window)
    {
        if (window is Dialog_ModSettings dialog)
        {
            Mod? owner = AccessTools.Field(typeof(Dialog_ModSettings), "mod")?.GetValue(dialog) as Mod;
            if (owner is UniversalSqueakerMod usMod)
            {
                return !usMod.TryOpenSettings();
            }
        }

        return true;
    }
}

// The stock dialog is only a launcher in this slice. Its PreClose WriteSettings must not
// consume another source's pending generation, including after a nested basic window discard.
[HarmonyPatch(typeof(Dialog_ModSettings), nameof(Dialog_ModSettings.PreClose))]
internal static class Patch_BasicSettingsShellClose
{
    private static void Prefix(Dialog_ModSettings __instance, out UniversalSqueakerMod? __state)
    {
        __state = AccessTools.Field(typeof(Dialog_ModSettings), "mod")?.GetValue(__instance) as UniversalSqueakerMod;
        __state?.BeginShellClose();
    }
    private static void Finalizer(UniversalSqueakerMod? __state) => __state?.EndShellClose();
}
