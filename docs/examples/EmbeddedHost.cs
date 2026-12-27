using System;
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

// This preference belongs to Worker itself. A delegated session never opens
// the private voice file, including when the player requests autonomy on restart.
public sealed class WorkerPreferences : ModSettings
{
    public bool delegateToUs;
    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref delegateToUs, "delegateToUs", false);
    }
}

public sealed class WorkerMod : Mod
{
    public UsHostBinding Service { get; }
    internal static EmbeddedSettings? Voices { get; private set; }
    private readonly UsClient? client;
    private readonly WorkerPreferences? preferences;
    private readonly bool requestedDelegation;
    private bool Delegated => requestedDelegation && client?.CanWrite == false;
    private bool preferenceChanged;
    private string editFailure = "";

    public WorkerMod(ModContentPack content) : base(content)
    {
        Service = UsHost.Attach(content);
        if (!Service.IsAccepted) return;
        FinishedNotification.Register();
        client = new UsClient(Service);
        preferences = GetSettings<WorkerPreferences>();
        requestedDelegation = preferences.delegateToUs && client.DelegateTo("coahuilite.universalsqueaker");
        // Only an autonomous route receives this catalog callback and opens the file.
        Voices = new EmbeddedSettings(client, content);

        var harmony = new Harmony(content.PackageId);
        harmony.CreateClassProcessor(typeof(WorkerArrival)).Patch();
        harmony.CreateClassProcessor(typeof(WorkerFinished)).Patch();
        harmony.CreateClassProcessor(typeof(WorkerUpdates)).Patch();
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
            if (request != preferences.delegateToUs)
            {
                preferences.delegateToUs = request;
                preferenceChanged = true;
            }
            if (Delegated)
            {
                layout.Label(request
                    ? "Change playback and diagnostics in Universal Squeaker. Worker Voices keeps its own settings for later."
                    : "Restart to restore your Worker Voices settings. Universal Squeaker stays in control until then.");
                if (!Service.IsReady) layout.Label(Service.Failure);
                return;
            }
            if (request) layout.Label("These settings stay active until restart. Worker Voices keeps control if Universal Squeaker does not connect.");
            if (Voices is not { } settings) return;
            if (settings.Writable)
            {
                bool enabled = settings.Enabled;
                layout.CheckboxLabeled("Enable Worker playback", ref enabled);
                if (enabled != settings.Enabled) ReportEdit(settings.SetEnabled(enabled), "Worker playback");
                if (PackState is bool selected)
                {
                    bool value = selected;
                    layout.CheckboxLabeled("Worker voice for humans", ref value);
                    if (value != selected) ReportEdit(SetPack(value), "the human voice pack");
                    if (layout.ButtonText("Set selection volume to 50%")) SelectionVolume(settings, 0.5);
                    if (layout.ButtonText("Inherit selection volume")) SelectionVolume(settings, null);
                }
                else layout.Label("WorkerVoice is unavailable.");
                if (settings.ReadPack("WorkerSettlement") is bool settlements)
                {
                    bool value = settlements;
                    layout.CheckboxLabeled("Signal when selecting a settlement", ref value);
                    if (value != settlements) ReportEdit(settings.SetPack("WorkerSettlement", value), "the settlement signal");
                }
                string mode = settings.Logging;
                if (layout.ButtonText($"Worker diagnostics · {mode} (click to change)"))
                {
                    string next = mode switch { "Auto" => "Enabled", "Enabled" => "Disabled", _ => "Auto" };
                    ReportEdit(settings.SetLogging(next), "diagnostics");
                }
                layout.Label(settings.Logging switch
                {
                    "Enabled" => "Log playback decisions for Worker Voices.",
                    "Disabled" => "Skip playback diagnostics for Worker Voices.",
                    _ => "Auto logs Worker Voices playback decisions in development builds only."
                });
            }
            if (editFailure.Length != 0) layout.Label(editFailure);
            if (!Service.IsReady) layout.Label("Playback unavailable. " + Service.Failure);
            layout.Label($"Settings saved this session: {settings.PhysicalSaveCount}");
            if (settings.SavePending) layout.Label("Unsaved changes");
            if (settings.SaveFailure.Length != 0) layout.Label("Settings unavailable or unsaved. " + settings.SaveFailure);
            if (settings.PublicationPending) layout.Label("Waiting to apply changes. " + settings.PublicationFailure);
            if ((settings.SaveFailure.Length != 0 || settings.PublicationPending) && layout.ButtonText("Retry"))
                settings.Retry();
        }
        finally { layout.End(); }
    }

    private void ReportEdit(bool accepted, string setting)
        => editFailure = accepted ? "" : $"Could not change {setting}. Your previous choice is still in use.";

    // The switch, pitch, other actions and inherited defaults do not belong to
    // this command. Explicit null removes just the selected volume override.
    private void SelectionVolume(EmbeddedSettings settings, double? volume)
    {
        var patch = new UsOverride
        {
            Family = "Pawn", Target = "Human", Action = "us.core/Select",
            Values = new JsonObject { ["Volume"] = JsonValue.Create(volume) }
        };
        bool accepted = settings.CommitFields(patch, out var reason);
        editFailure = accepted ? "" : "Could not save selection volume. " + reason;
    }

    public override void WriteSettings()
    {
        if (!Service.IsAccepted) return;
        if (!Delegated) Voices?.Flush();
        if (preferenceChanged)
        {
            base.WriteSettings();
            preferenceChanged = false;
        }
    }

    public bool? PackState => Voices?.ReadPack("WorkerVoice");
    public bool SetPack(bool enabled) => Voices?.SetPack("WorkerVoice", enabled) == true;
}

// Products with their own main-thread update can call Tick there instead.
[HarmonyPatch(typeof(Root), nameof(Root.Update))]
internal static class WorkerUpdates
{
    private static void Postfix(bool ___destroyed)
    {
        if (!___destroyed && !LongEventHandler.ShouldWaitForEvent && Scribe.mode == LoadSaveMode.Inactive)
            WorkerMod.Voices?.Tick();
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
        announced = new(game);
        SqueakerNotifications.TryProcess(__instance, "example.worker/ColonyReady");
    }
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
