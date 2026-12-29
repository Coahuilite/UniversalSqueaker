using System;
using HarmonyLib;
using UniversalSqueaker;
using UniversalSqueaker.Authoring;
using UniversalSqueaker.Responses;
using Verse.AI;
using RimWorld;
using UniversalSqueaker.Hosting;
using UniversalSqueaker.Sdk;
using UnityEngine;
using Verse;

namespace Example.Companion;

public sealed class CompanionMod : Mod
{
    public UsHostBinding Service { get; }
    internal static EmbeddedSettings? Voices { get; private set; }
    private string editFailure = "";

    public CompanionMod(ModContentPack content) : base(content)
    {
        Service = UsHost.Attach(content);
        if (!Service.IsAccepted) return;

        Voices = new EmbeddedSettings(new UsClient(Service), content);
        SqueakerNotifications.Declare(CompanionArrival.Contract);
        var harmony = new Harmony(content.PackageId);
        harmony.CreateClassProcessor(typeof(CompanionUpdates)).Patch();
        harmony.CreateClassProcessor(typeof(CompanionArrival)).Patch();
    }

    public override string SettingsCategory() => "Companion Chirps";

    public override void DoSettingsWindowContents(Rect rect)
    {
        var layout = new Listing_Standard();
        layout.Begin(rect);
        try
        {
            if (!Service.IsAccepted || Voices is not { } settings)
            {
                layout.Label("Companion Chirps unavailable. " + Service.Failure);
                return;
            }

            if (settings.Writable)
            {
                bool enabled = settings.Enabled;
                layout.CheckboxLabeled("Enable Companion playback", ref enabled);
                if (enabled != settings.Enabled) ReportEdit(settings.SetEnabled(enabled));
                DrawPack(layout, settings, "CompanionHuman", "Chirp on human selection and move orders");
                DrawPack(layout, settings, "CompanionSteel", "Tap on steel selection");
                if (layout.ButtonText("Companion playback details: " + settings.Logging))
                    ReportEdit(settings.SetLogging(settings.Logging switch { "Auto" => "Enabled", "Enabled" => "Disabled", _ => "Auto" }));
            }

            if (!Service.IsReady) layout.Label("Playback unavailable. " + Service.Failure);
            if (editFailure.Length != 0) layout.Label(editFailure);
            if (settings.SavePending) layout.Label("Unsaved changes");
            if (settings.SaveFailure.Length != 0) layout.Label("Could not load or save settings. " + settings.SaveFailure);
            if (settings.PublicationPending) layout.Label("Waiting to apply changes. " + settings.PublicationFailure);
            if ((settings.SaveFailure.Length != 0 || settings.PublicationPending) && layout.ButtonText("Retry"))
                settings.Retry();
        }
        finally { layout.End(); }
    }

    private void DrawPack(Listing_Standard layout, EmbeddedSettings settings, string pack, string label)
    {
        if (settings.ReadPack(pack) is not bool selected)
        {
            layout.Label(pack + " is unavailable.");
            return;
        }
        bool value = selected;
        layout.CheckboxLabeled(label, ref value);
        if (value != selected) ReportEdit(settings.SetPack(pack, value));
    }

    private void ReportEdit(bool accepted)
        => editFailure = accepted ? "" : "Could not change this setting. Your previous choice is still in use.";

    public override void WriteSettings() => Voices?.Flush();
}

// Signal a completed go-to order while the player is watching a home map.
// This example exercises an author callback without polling the game or writing its save.
public sealed class CompanionMap : IUsDefinitionProvider, IUsFactSource
{
    internal const string Fact = "example.companion/ViewingHome";
    public string Key => Fact;
    public void Collect(ProviderBatch batch) => batch.AddFactSource(this);
    public Truth Capture(string subject) => Find.CurrentMap?.IsPlayerHome == true ? Truth.True : Truth.False;
}

[HarmonyPatch(typeof(JobDriver), "Cleanup", new Type[] { typeof(JobCondition) })]
internal static class CompanionArrival
{
    internal static readonly NotificationContract Contract = new("example.companion/Arrived", 120);

    private static void Postfix(JobDriver __instance, JobCondition __0, bool __runOriginal)
    {
        if (!__runOriginal || __0 != JobCondition.Succeeded || __instance.job?.def?.defName != "Goto"
            || __instance.pawn is not { Spawned: true, IsFreeColonist: true } pawn
            || pawn.Map != Find.CurrentMap || pawn.def.defName != "Human") return;
        SqueakerNotifications.TryProcess(pawn, Contract);
    }
}

// This update only services our own settings.
[HarmonyPatch(typeof(Root), nameof(Root.Update))]
internal static class CompanionUpdates
{
    private static void Postfix(bool ___destroyed)
    {
        if (!___destroyed && !LongEventHandler.ShouldWaitForEvent && Scribe.mode == LoadSaveMode.Inactive)
            CompanionMod.Voices?.Tick();
    }
}
