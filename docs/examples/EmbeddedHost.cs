using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using HarmonyLib;
using RimWorld;
using UniversalSqueaker;
using UniversalSqueaker.Hosting;
using UniversalSqueaker.Sdk;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Example.Worker;

// Store embedded host preferences in standard RimWorld ModSettings.
public sealed class WorkerPreferences : ModSettings
{
    public bool delegateToUs;
    public bool enabled = true;
    public bool workerVoice = true;
    public bool workerSettlement = true;
    public string logging = "Auto";
    public bool hasSelectVolume;
    public double selectVolume = 1.0;
    public bool hasWorkVolume;
    public double workVolume = 1.0;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref delegateToUs, "delegateToUs", false);
        Scribe_Values.Look(ref enabled, "enabled", true);
        Scribe_Values.Look(ref workerVoice, "workerVoice", true);
        Scribe_Values.Look(ref workerSettlement, "workerSettlement", true);
        Scribe_Values.Look(ref logging, "logging", "Auto");
        Scribe_Values.Look(ref hasSelectVolume, "hasSelectVolume", false);
        Scribe_Values.Look(ref selectVolume, "selectVolume", 1.0);
        Scribe_Values.Look(ref hasWorkVolume, "hasWorkVolume", false);
        Scribe_Values.Look(ref workVolume, "workVolume", 1.0);
    }
}

public sealed class WorkerMod : Mod
{
    internal static WorkerMod? Instance { get; private set; }
    public UsHostBinding Service { get; }
    private readonly UsClient? client;
    private readonly WorkerPreferences? preferences;
    private readonly bool requestedDelegation;
    private UsCatalog? catalog;
    private bool Delegated => requestedDelegation && client?.CanWrite == false;
    private string publishFailure = "";

    public WorkerMod(ModContentPack content) : base(content)
    {
        Instance = this;
        Service = UsHost.Attach(content);
        if (!Service.IsAccepted) return;
        FinishedNotification.Register();
        client = new UsClient(Service);
        preferences = GetSettings<WorkerPreferences>();
        requestedDelegation = preferences.delegateToUs && client.DelegateTo("coahuilite.universalsqueaker");
        client.OnCatalog(available =>
        {
            catalog = available;
            Publish();
        });

        var harmony = new Harmony(content.PackageId);
        harmony.CreateClassProcessor(typeof(WorkerArrival)).Patch();
        harmony.CreateClassProcessor(typeof(WorkerFinished)).Patch();
    }

    public override string SettingsCategory() => "Worker Voices";

    public override void DoSettingsWindowContents(Rect rect)
    {
        var layout = new Listing_Standard();
        layout.Begin(rect);
        try
        {
            if (!Service.IsAccepted || preferences == null)
            {
                layout.Label("Worker audio unavailable. " + Service.Failure);
                return;
            }
            layout.Label(Delegated ? "Managed by Universal Squeaker" : "Managed by Worker Voices");
            if (client?.PackVolume("WorkerVoice") is { } volume)
                layout.Label($"Worker voice pack default volume: {volume * 100:0.#}%");
            else layout.Label("Worker voice pack default unavailable.");
            bool request = preferences.delegateToUs;
            layout.CheckboxLabeled("Use Universal Squeaker after restarting RimWorld", ref request);
            if (request != preferences.delegateToUs) preferences.delegateToUs = request;
            if (Delegated)
            {
                layout.Label(request
                    ? "Change playback and diagnostics in Universal Squeaker. Worker Voices keeps its own settings for later."
                    : "Restart to restore your Worker Voices settings. Universal Squeaker stays in control until then.");
                if (!Service.IsReady) layout.Label(Service.Failure);
                return;
            }
            if (request) layout.Label("These settings stay active until restart. Worker Voices keeps control if Universal Squeaker does not connect.");
            if (catalog != null && client?.CanWrite == true)
            {
                bool enabled = preferences.enabled;
                layout.CheckboxLabeled("Enable Worker playback", ref enabled);
                if (enabled != preferences.enabled) ApplyWindowEdit(preferences.enabled, () => preferences.enabled = enabled, old => preferences.enabled = old);

                if (HasPack("WorkerVoice"))
                {
                    bool value = preferences.workerVoice;
                    layout.CheckboxLabeled("Worker voice for humans", ref value);
                    if (value != preferences.workerVoice) SetPack(value);
                    if (layout.ButtonText("Set selection volume to 50%"))
                        ApplyWindowEdit((preferences.hasSelectVolume, preferences.selectVolume),
                            () => { preferences.hasSelectVolume = true; preferences.selectVolume = 0.5; },
                            old => { preferences.hasSelectVolume = old.Item1; preferences.selectVolume = old.Item2; });
                    if (layout.ButtonText("Inherit selection volume"))
                        ApplyWindowEdit((preferences.hasSelectVolume, preferences.selectVolume),
                            () => { preferences.hasSelectVolume = false; },
                            old => { preferences.hasSelectVolume = old.Item1; preferences.selectVolume = old.Item2; });
                }
                else layout.Label("WorkerVoice is unavailable.");

                if (HasPack("WorkerSettlement"))
                {
                    bool value = preferences.workerSettlement;
                    layout.CheckboxLabeled("Signal when selecting a settlement", ref value);
                    if (value != preferences.workerSettlement) ApplyWindowEdit(preferences.workerSettlement, () => preferences.workerSettlement = value, old => preferences.workerSettlement = old);
                }

                if (layout.ButtonText($"Worker diagnostics · {preferences.logging} (click to change)"))
                {
                    string next = preferences.logging switch { "Auto" => "Enabled", "Enabled" => "Disabled", _ => "Auto" };
                    ApplyWindowEdit(preferences.logging, () => preferences.logging = next, old => preferences.logging = old);
                }
            }
            if (publishFailure.Length != 0) layout.Label("Could not apply settings: " + publishFailure);
            if (!Service.IsReady) layout.Label("Playback unavailable. " + Service.Failure);
        }
        finally { layout.End(); }
    }

    public override void WriteSettings()
    {
        if (Scribe.mode == LoadSaveMode.Inactive) base.WriteSettings();
    }

    private bool HasPack(string defName) => catalog?.Packs.Any(p => p.PackageId == client?.PackageId && p.DefName == defName) == true;

    internal bool SetWorkVolume(double? volume, out string diagnostic)
    {
        if (preferences == null || catalog == null || client?.CanWrite != true)
        {
            diagnostic = "SettingsAuthorityUnavailable";
            return false;
        }
        if (Scribe.mode != LoadSaveMode.Inactive)
        {
            diagnostic = "ScribeBusy";
            return false;
        }
        bool previousHas = preferences.hasWorkVolume;
        double previousValue = preferences.workVolume;
        preferences.hasWorkVolume = volume.HasValue;
        preferences.workVolume = volume ?? 1.0;
        diagnostic = Publish();
        if (diagnostic.Length != 0)
        {
            preferences.hasWorkVolume = previousHas;
            preferences.workVolume = previousValue;
            return false;
        }
        WriteSettings();
        return true;
    }

    internal string Publish()
    {
        if (client == null || preferences == null || catalog == null || !client.CanWrite)
            return publishFailure = "SettingsAuthorityUnavailable";
        var selections = new List<UsSelection>();
        AddSelection(selections, "WorkerVoice", preferences.workerVoice);
        AddSelection(selections, "WorkerSettlement", preferences.workerSettlement);
        var overrides = new List<UsOverride>();
        if (preferences.hasSelectVolume)
            overrides.Add(new UsOverride { Family = "Pawn", Target = "Human", Action = "us.core/Select", Values = new JsonObject { ["Volume"] = preferences.selectVolume } });
        if (preferences.hasWorkVolume)
            overrides.Add(new UsOverride { Family = "Pawn", Target = "Human", Action = "us.core/Work", Values = new JsonObject { ["Volume"] = preferences.workVolume } });
        var snapshot = new UsSnapshot
        {
            Enabled = preferences.enabled,
            Logging = preferences.logging is "Enabled" or "Disabled" ? preferences.logging : "Auto",
            Selections = selections.ToArray(),
            Overrides = overrides.ToArray()
        };
        return publishFailure = client.Publish(snapshot);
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

    private bool ApplyWindowEdit<T>(T previous, Action apply, Action<T> restore)
    {
        apply();
        if (Publish().Length == 0) return true;
        restore(previous);
        return false;
    }

    public bool? PackState => catalog != null && HasPack("WorkerVoice") ? preferences?.workerVoice : null;
    public bool SetPack(bool enabled)
    {
        if (preferences == null || !HasPack("WorkerVoice")) return false;
        return ApplyWindowEdit(preferences.workerVoice, () => preferences.workerVoice = enabled, old => preferences.workerVoice = old);
    }
}

// Keep the XML notification and the C# contract independent.
[HarmonyPatch(typeof(Pawn), nameof(Pawn.SpawnSetup))]
internal static class WorkerArrival
{
    private static System.WeakReference<Game>? announced;

    private static void Postfix(Pawn __instance, bool respawningAfterLoad, bool __runOriginal)
    {
        if (!__runOriginal || respawningAfterLoad || Current.ProgramState != ProgramState.Playing
            || Current.Game is not { } game || !__instance.Spawned || __instance.def.defName != "Human"
            || !__instance.IsFreeColonist || __instance.Downed || !__instance.Awake()) return;
        if (announced != null && announced.TryGetTarget(out var previous) && ReferenceEquals(previous, game)) return;
        if (TryAnnounceColonyReady(__instance)) announced = new(game);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool TryAnnounceColonyReady(Pawn pawn)
        => SqueakerNotifications.TryProcess(pawn, "example.worker/ColonyReady");
}

[HarmonyPatch(typeof(JobDriver), "Cleanup", new Type[] { typeof(JobCondition) })]
internal static class WorkerFinished
{
    private static void Postfix(JobDriver __instance, JobCondition __0, bool __runOriginal)
    {
        if (!__runOriginal || __0 != JobCondition.Succeeded || __instance.job?.def?.defName != "DoBill"
            || __instance.pawn is not { Spawned: true, IsFreeColonist: true } worker || worker.def.defName != "Human") return;
        FinishedNotification.TryProcessWorkFinished(worker);
    }
}
