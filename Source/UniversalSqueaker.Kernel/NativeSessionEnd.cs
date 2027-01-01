using System;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Verse;
using Verse.Profile;

namespace UniversalSqueaker;

// Earlier builds emitted an empty GameComponent marker. Only skip that exact empty
// node in the transient reader. Never edit a save or drop an unknown payload.
[HarmonyPatch(typeof(BackCompatibility), nameof(BackCompatibility.PreLoadSavegame))]
internal static class RetiredSessionMarker
{
    private static void Postfix()
    {
        if (Scribe.mode != LoadSaveMode.LoadingVars
            || Scribe.loader.curXmlParent?["components"] is not { } components) return;
        for (var item = components.LastChild; item != null; item = item.PreviousSibling)
        {
            if (item is System.Xml.XmlElement { Name: "li", HasChildNodes: false } node
                && node.Attributes.Count == 1 && node.GetAttribute("Class") == "UniversalSqueaker.ResponseSessionLifecycle")
            {
                components.RemoveChild(node);
                return;
            }
        }
    }
}

// GameComponent instances are deep-saved by Verse, even with an empty ExposeData.
// Observe the same native callbacks without adding a mod-owned type to a save.
[HarmonyPatch(typeof(GameComponentUtility), nameof(GameComponentUtility.LoadedGame))]
internal static class NativeGameLoaded
{
    private static void Postfix(bool __runOriginal)
    {
        if (__runOriginal && Current.Game is { } game) SqueakerRuntime.WorldReady(game);
    }
}

[HarmonyPatch(typeof(GameComponentUtility), nameof(GameComponentUtility.StartedNewGame))]
internal static class NativeGameStarted
{
    private static void Postfix(bool __runOriginal)
    {
        if (__runOriginal && Current.Game is { } game) SqueakerRuntime.WorldReady(game);
    }
}

[HarmonyPatch(typeof(GameComponentUtility), nameof(GameComponentUtility.GameComponentTick))]
internal static class NativeObjectMaintenance
{
    private static void Postfix(bool __runOriginal)
    {
        if (__runOriginal && KernelComposition.Published) SqueakerRuntime.MaintainObjects();
    }
}

// In 1.7.5028 both GoToMainMenu and LoadGame dispose the old Game before
// the loader clears its maps. A later prefix can still cancel Dispose.
[HarmonyPatch(typeof(Game), nameof(Game.Dispose))]
internal static class NativeSessionEnd
{
    private static void Postfix(Game __instance, bool __runOriginal)
    {
        if (__runOriginal) SqueakerRuntime.GameEnded(__instance);
    }
}

// SaveAndQuitToMainMenu in commitment mode clears the world without disposing
// the Game. Capture its identity before the call, and only act on completion.
[HarmonyPatch(typeof(MemoryUtility), nameof(MemoryUtility.ClearAllMapsAndWorld))]
internal static class NativeWorldCleared
{
    private static void Prefix(out Game? __state) => __state = Current.Game;

    private static void Postfix(Game? __state, bool __runOriginal)
    {
        if (__runOriginal && __state != null) SqueakerRuntime.GameEnded(__state);
    }
}

public static partial class SqueakerRuntime
{
    // A Game is its own generation. An ended Game can remain Current while the
    // scene changes. Neither the retirement marker nor a queued drain roots it.
    private sealed class Lifetime
    {
        internal volatile bool Ready;
        internal volatile bool Ended;
    }

    private static readonly ConditionalWeakTable<Game, Lifetime> lifetimes = new();
    private static Lifetime? active;

    internal static bool HasEnded(Game game) => lifetimes.TryGetValue(game, out var life) && life.Ended;

    private static bool InCurrentGame => active is { Ended: false } && Current.Game is { } game
        && lifetimes.TryGetValue(game, out var life) && ReferenceEquals(active, life);

    internal static void WorldReady(Game game)
    {
        if (!ReferenceEquals(Current.Game, game)) return;
        var life = lifetimes.GetValue(game, static _ => new Lifetime());
        if (life.Ended || life.Ready) return;
        life.Ready = true;
        RequestLifecycle();
    }

    internal static void GameEnded(Game game)
    {
        var life = lifetimes.GetValue(game, static _ => new Lifetime());
        if (life.Ended) return;
        life.Ended = true;
        UsIngestionObservation.Reset(game);
        RequestLifecycle();
    }

    // The caller withdraws this runtime from routing first. Detach its owners and
    // revoke late output before native End can call back into another live domain.
    internal static void ReleaseDomain(RuntimeDomain runtime)
    {
        if (!UnityData.IsInMainThread) throw new InvalidOperationException("GameRuntimeOwnerThreadRequired");
        var exiting = sessions.Where(pair => ReferenceEquals(pair.Key.Runtime, runtime)).ToArray();
        lock (sessions)
        {
            foreach (var pair in exiting)
            {
                sessions.Remove(pair.Key);
                if (pair.Value is ObjectResponseAdapter item) maintained.Remove(item);
            }
        }
        SqueakPeriodicPopulation.ReleaseDomain(runtime);
        UsInstanceOutput.ReleaseDomain(runtime);
        foreach (var pair in exiting) pair.Value.Release();
    }

    private static void RequestLifecycle()
    {
        if (UnityData.IsInMainThread) ApplyPendingMainThreadLifecycle();
        else LongEventHandler.ExecuteWhenFinished(ApplyPendingMainThreadLifecycle);
    }

    private static void ApplyPendingMainThreadLifecycle()
    {
        if (!UnityData.IsInMainThread || resetting) return;
        SqueakPeriodicPopulation.ReleaseEndedGame();
        if (active != null && !InCurrentGame)
        {
            active.Ended = true;
            active = null;
            ReleaseSessionsOnMainThread();
        }

        // Re-read after stopping sounds. A native callback may have changed
        // the game again. A delayed drain never publishes a captured Game.
        if (Current.Game is { } game && lifetimes.TryGetValue(game, out var life)
            && life.Ready && !life.Ended && !ReferenceEquals(active, life))
        {
            active = life;
            RetryPendingAudio();
        }
    }
}
