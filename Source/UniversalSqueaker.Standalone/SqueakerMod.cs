using System;
using HarmonyLib;
using UnityEngine;
using Verse;
using UniversalSqueaker.Bootstrap;

namespace UniversalSqueaker;

/// <summary>The only independent Mod entry. Registration supplies the original physical identity;
/// it has no static dependency on the elected Core or Kernel.</summary>
public sealed class SqueakerMod : Mod
{
    public const string PackageId = "coahuilite.universalsqueaker";
    public static SqueakerMod? Instance { get; private set; }
    private readonly SettingsWindowOwner windows;
    private int shellClosing;
    public SqueakerMod(ModContentPack content) : base(content)
    {
        windows = new SettingsWindowOwner(content.RootDir);
        Instance = this;
        string failure = UsLocatorEntry.AttachStandalone(content, GetType().Name);
        if (failure.Length != 0) DiscoveryRuntime.Failure = failure;
        var harmony = new Harmony(PackageId + ".standalone");
        // One optional native entry can drift without disabling the other entries or the
        // no-extra-write fallback shell close. Each processor owns only its own class.
        foreach (var patch in new[] { typeof(Patch_BasicSettingsShellClose),
            typeof(Patch_RedirectModSettingsWindow), typeof(Patch_USMainMenuEntry), typeof(Patch_USOptionsEntry) })
        {
            try { harmony.CreateClassProcessor(patch).Patch(); }
            catch (Exception error)
            {
                UsLocatorEntry.Report(1, "NativeSettingsEntryUnavailable:" + patch.Name + ":" + error.GetType().Name);
            }
        }
    }
    public override string SettingsCategory() => "US.SettingsCategory".Translate();
    public override void DoSettingsWindowContents(Rect rect) => windows.DrawShell(rect);
    public override void WriteSettings() { if (shellClosing == 0 && DiscoveryRuntime.Ready) DiscoveryRuntime.Kernel?.Flush(); }
    internal void BeginShellClose() => shellClosing++;
    internal void EndShellClose() => shellClosing--;
    public void OpenSettings() => windows.TryOpen();
    internal bool TryOpenSettings() => windows.TryOpen();
    internal static bool ShowMainMenu => DiscoveryRuntime.Kernel?.MainMenuEntry ?? true;
    internal static bool ShowOptions => DiscoveryRuntime.Kernel?.OptionsEntry ?? true;
    internal static bool SuggestAssignment => Instance?.windows.SuggestAssignment == true;
    internal static string EntryLabel(bool mainMenu = false)
    {
        string label = (mainMenu && SuggestAssignment ? "US.Panel.EntryAssign" : "US.UI.Entry").Translate();
        if (!DiscoveryRuntime.Ready || DiscoveryRuntime.Kernel is not { } kernel) return label;
        string status = UI.FieldText.OutputLabel(kernel.EntryStatus);
        return status == "" ? label : label + (mainMenu ? " · " : "\n") + status;
    }

    internal static string EntryHint => (SuggestAssignment ? "US.Panel.EntryHint".Translate().ToString() + "\n" : "")
        + "US.Panel.Shift".Translate().ToString()
        + (ModsConfig.IsActive("coahuilite.icespar") ? "\n" + "US.Ice.ResetGesture".Translate() : "");
    internal static bool SettingsOpen => Instance?.windows.IsOpen == true;
}
