using HarmonyLib;
using Verse;

namespace UniversalSqueaker;

/// <summary>Process/Mod-lifetime main-thread pump, independent of maps, simulation and windows.</summary>
internal static class GameSettingsMaintenance
{
    private static GameSettingsPersistence? writer;
    private static int lastFrame = -1;

    // A single native callback services the product's queue even after every window has closed.
    internal static void Start(GameSettingsPersistence owner)
    {
        if (ReferenceEquals(writer, owner)) return;
        writer = owner;
        lastFrame = -1;
    }

    internal static void Update(bool rootDestroyed)
    {
        if (writer == null || rootDestroyed || !UnityData.IsInMainThread
            || LongEventHandler.ShouldWaitForEvent || Scribe.mode != LoadSaveMode.Inactive) return;
        // A scene handover or duplicate callback in one frame gets one periodic pass,
        // including while paused or without a map.
        int frame = Waylith.Time.FrameCount;
        if (lastFrame == frame) return;
        lastFrame = frame;
        if (!writer.WindowWritable) return;
        writer.Tick();
        OfficialProduct.Instance?.RefreshLanguage();
    }
}

[HarmonyPatch(typeof(Root), nameof(Root.Update))]
internal static class Patch_Root_SettingsMaintenance
{
    private static void Postfix(bool ___destroyed) => GameSettingsMaintenance.Update(___destroyed);
}
