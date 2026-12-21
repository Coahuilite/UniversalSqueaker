using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace UniversalSqueaker;

/// <summary>Only the native entry rows; the active settings owner supplies the window.</summary>
[HarmonyPatch(typeof(MainMenuDrawer), nameof(MainMenuDrawer.DoMainMenuControls))]
internal static class Patch_USMainMenuEntry
{
    private static readonly MethodInfo Listing = AccessTools.Method(typeof(OptionListingUtility),
        nameof(OptionListingUtility.DrawOptionListing), new[] { typeof(Rect), typeof(List<ListableOption>) });
    private static readonly MethodInfo WithEntry = AccessTools.Method(typeof(Patch_USMainMenuEntry), nameof(DrawPlayOptions));

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var sites = code.Where(i => i.Calls(Listing)).ToArray();
        // The play list then the separate web-links list. Preserve all original IL on drift.
        if (sites.Length != 2)
        {
            return code;
        }
        sites[0].opcode = OpCodes.Call;
        sites[0].operand = WithEntry;
        return code;
    }

    private static float DrawPlayOptions(Rect rect, List<ListableOption> options)
    {
        if (Current.ProgramState == ProgramState.Entry && UniversalSqueakerMod.Instance != null && UniversalSqueakerMod.ShowMainMenu)
            options.Insert(Math.Max(0, options.Count - 1), new VoicesOption(UniversalSqueakerMod.Instance));
        return OptionListingUtility.DrawOptionListing(rect, options);
    }

    private sealed class VoicesOption(UniversalSqueakerMod mod)
        : ListableOption(UniversalSqueakerMod.EntryLabel(mainMenu: true), mod.OpenSettings)
    {
        public override float DrawOption(Vector2 pos, float width)
        {
            float height = base.DrawOption(pos, width);
            TooltipHandler.TipRegion(new Rect(pos.x, pos.y, width, height), UniversalSqueakerMod.EntryHint);
            return height;
        }
    }
}

// No OptionCategoryDef: vanilla rejects unofficial category definitions. Add one local row without
// replacing the category loop, its selected category, the options body, OK or another mod's entries.
[HarmonyPatch(typeof(Dialog_Options), nameof(Dialog_Options.DoWindowContents))]
[StaticConstructorOnStartup]
internal static class Patch_USOptionsEntry
{
    private static Texture2D? microphone;
    private static readonly FieldInfo? HasModSettings = AccessTools.Field(typeof(Dialog_Options), "hasModSettings");
    private static void Postfix(Dialog_Options __instance, Rect inRect)
    {
        if (UniversalSqueakerMod.Instance == null || !UniversalSqueakerMod.ShowOptions || HasModSettings == null) return;
        bool hasMods = (bool)HasModSettings.GetValue(__instance)!;
        int rows = DefDatabase<OptionCategoryDef>.AllDefs.Count(category =>
            (Prefs.DevMode || !category.isDev) && category.modContentPack.IsOfficialMod
            && (category != OptionCategoryDefOf.Mods || hasMods));
        var rect = new Rect(4, rows * 50f + 4, 152, 40);
        if (rect.yMax > inRect.height - 50) return;
        // Use the same category background/hit primitive as Dialog_Options.DoCategoryRow,
        // not its brown command-button chrome. This row opens a child, never selects a fake Def.
        GameFont font = Text.Font;
        TextAnchor anchor = Text.Anchor;
        try
        {
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.DrawOptionBackground(rect, UniversalSqueakerMod.SettingsOpen);
            if (Widgets.ButtonInvisible(rect))
            {
                SoundDefOf.Click.PlayOneShotOnCamera();
                UniversalSqueakerMod.Instance.OpenSettings();
            }
            // A language reload can unload borrowed game textures. Use the native null check.
            if (microphone == null) microphone = ContentFinder<Texture2D>.Get("UI/Icons/USMicrophone", false);
            if (microphone != null && microphone != BaseContent.BadTex)
                Widgets.DrawTextureFitted(new Rect(rect.x + 10f, rect.y + (rect.height - 20f) * .5f, 20f, 20f), microphone, 1f);
            var labelRect = new Rect(rect.x + 40f, rect.y, rect.width - 50f, rect.height);
            Widgets.Label(labelRect, UniversalSqueakerMod.EntryLabel());
            TooltipHandler.TipRegion(rect, UniversalSqueakerMod.EntryHint);
        }
        finally
        {
            Text.Font = font;
            Text.Anchor = anchor;
        }
    }
}
