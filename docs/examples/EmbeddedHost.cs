using UniversalSqueaker;
using UniversalSqueaker.Hosting;
using HarmonyLib;
using RimWorld;
using Verse;
using UnityEngine;

namespace Example.Worker;

// Supply the framework payload in this mod, with its own About and voice pack declaration.
public sealed class WorkerMod : Mod
{
    public UsHostBinding Service { get; }

    public WorkerMod(ModContentPack content) : base(content)
    {
        Service = UsHost.Attach(content);
        if (Service.IsAccepted) new Harmony(content.PackageId).CreateClassProcessor(typeof(WorkerArrival)).Patch();
    }

    public override string SettingsCategory() => Service.IsManaged ? "" : "Worker Voices";

    public override void DoSettingsWindowContents(Rect rect)
    {
        if (Service.IsManaged) return;
        var layout = new Listing_Standard();
        layout.Begin(rect);
        var state = PackState;
        if (Service.CanWriteSettings && state is OwnPackResult.Enabled or OwnPackResult.Disabled)
        {
            bool enabled = state == OwnPackResult.Enabled;
            layout.CheckboxLabeled("Worker voice", ref enabled);
            if (enabled != (state == OwnPackResult.Enabled)) state = SetPack(enabled);
        }
        else layout.Label(Service.IsReady ? state.ToString() : Service.Failure);
        if (Service.SavePending) layout.Label("Saving…");
        if (Service.SaveFailure.Length > 0) layout.Label(Service.SaveFailure);
        layout.End();
    }

    public OwnPackResult PackState => UsHostPacks.Read("WorkerVoice");
    public OwnPackResult SetPack(bool enabled) => UsHostPacks.SetEnabled("WorkerVoice", enabled);
}

// Announce the first newly arrived worker. A loaded colony can still be inside drop pods.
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
