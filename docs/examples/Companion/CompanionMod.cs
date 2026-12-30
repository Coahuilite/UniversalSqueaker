using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UniversalSqueaker;
using UniversalSqueaker.Authoring;
using UniversalSqueaker.Hosting;
using UniversalSqueaker.Responses;
using UniversalSqueaker.Sdk;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Example.Companion;

public sealed class CompanionSettings : ModSettings
{
    public bool enabled = true;
    public bool companionHuman = true;
    public bool companionSteel = true;
    public string logging = "Auto";

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref enabled, "enabled", true);
        Scribe_Values.Look(ref companionHuman, "companionHuman", true);
        Scribe_Values.Look(ref companionSteel, "companionSteel", true);
        Scribe_Values.Look(ref logging, "logging", "Auto");
    }
}

public sealed class CompanionMod : Mod
{
    public UsHostBinding Service { get; }
    private readonly UsClient? client;
    private readonly CompanionSettings? settings;
    private UsCatalog? catalog;
    private string publishFailure = "";

    public CompanionMod(ModContentPack content) : base(content)
    {
        Service = UsHost.Attach(content);
        if (!Service.IsAccepted) return;

        client = new UsClient(Service);
        settings = GetSettings<CompanionSettings>();
        client.OnCatalog(available =>
        {
            catalog = available;
            Publish();
        });
        SqueakerNotifications.Declare(CompanionArrival.Contract);
        var harmony = new Harmony(content.PackageId);
        harmony.CreateClassProcessor(typeof(CompanionArrival)).Patch();
    }

    public override string SettingsCategory() => "Companion Chirps";

    public override void DoSettingsWindowContents(Rect rect)
    {
        var layout = new Listing_Standard();
        layout.Begin(rect);
        try
        {
            if (!Service.IsAccepted || settings == null)
            {
                layout.Label("Companion Chirps unavailable. " + Service.Failure);
                return;
            }
            if (catalog != null && client?.CanWrite == true)
            {
                bool enabled = settings.enabled;
                layout.CheckboxLabeled("Enable Companion playback", ref enabled);
                if (enabled != settings.enabled) { settings.enabled = enabled; Publish(); }
                DrawPack(layout, "CompanionHuman", "Chirp on human selection and move orders", ref settings.companionHuman);
                DrawPack(layout, "CompanionSteel", "Tap on steel selection", ref settings.companionSteel);
                if (layout.ButtonText("Companion playback details: " + settings.logging))
                {
                    settings.logging = settings.logging switch { "Auto" => "Enabled", "Enabled" => "Disabled", _ => "Auto" };
                    Publish();
                }
            }
            if (!Service.IsReady) layout.Label("Playback unavailable. " + Service.Failure);
            if (publishFailure.Length != 0) layout.Label("Could not apply settings: " + publishFailure);
        }
        finally { layout.End(); }
    }

    private void DrawPack(Listing_Standard layout, string defName, string label, ref bool value)
    {
        if (catalog?.Packs.Any(p => p.PackageId == client?.PackageId && p.DefName == defName) != true)
        {
            layout.Label(defName + " is unavailable.");
            return;
        }
        bool next = value;
        layout.CheckboxLabeled(label, ref next);
        if (next != value) { value = next; Publish(); }
    }

    private void Publish()
    {
        if (client == null || settings == null || catalog == null || !client.CanWrite) return;
        var selections = new List<UsSelection>();
        AddSelection(selections, "CompanionHuman", settings.companionHuman);
        AddSelection(selections, "CompanionSteel", settings.companionSteel);
        publishFailure = client.Publish(new UsSnapshot
        {
            Enabled = settings.enabled,
            Logging = settings.logging is "Enabled" or "Disabled" ? settings.logging : "Auto",
            Selections = selections.ToArray()
        });
    }

    private void AddSelection(List<UsSelection> rows, string defName, bool selected)
    {
        var pack = catalog?.Packs.FirstOrDefault(p => p.PackageId == client?.PackageId && p.DefName == defName);
        if (pack == null) return;
        rows.Add(new UsSelection
        {
            Family = pack.Family, Namespace = pack.Namespace, Target = pack.Target, Child = pack.Child,
            Keys = selected ? new[] { pack.Key } : Array.Empty<string>()
        });
    }

    public override void WriteSettings()
    {
        if (Scribe.mode == LoadSaveMode.Inactive) base.WriteSettings();
    }
}

// Signal a completed go-to order while the player is watching a home map.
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
        TryProcessArrived(pawn);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool TryProcessArrived(Pawn pawn)
        => SqueakerNotifications.TryProcess(pawn, Contract);
}
