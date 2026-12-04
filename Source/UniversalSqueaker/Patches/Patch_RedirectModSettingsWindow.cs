using HarmonyLib;
using RimWorld;
using Verse;
#if !US_SPLIT_STANDALONE
using UniversalSqueaker.UI;
#endif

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
            if (owner is SqueakerMod usMod)
            {
#if US_SPLIT_STANDALONE
                return !usMod.TryOpenSettings();
#else
                usMod.OpenSettings();
                return false;
#endif
            }
        }

        return true;
    }
}

#if US_SPLIT_STANDALONE
// The stock dialog is only a launcher in this slice. Its PreClose WriteSettings must not
// consume another source's pending generation, including after a nested basic window discard.
[HarmonyPatch(typeof(Dialog_ModSettings), nameof(Dialog_ModSettings.PreClose))]
internal static class Patch_BasicSettingsShellClose
{
    private static void Prefix(Dialog_ModSettings __instance, out SqueakerMod? __state)
    {
        __state = AccessTools.Field(typeof(Dialog_ModSettings), "mod")?.GetValue(__instance) as SqueakerMod;
        __state?.BeginShellClose();
    }
    private static void Finalizer(SqueakerMod? __state) => __state?.EndShellClose();
}
#endif
