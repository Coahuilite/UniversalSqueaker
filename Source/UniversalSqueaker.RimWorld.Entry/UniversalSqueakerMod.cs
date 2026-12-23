using System;
using HarmonyLib;
using UnityEngine;
using Verse;
using UniversalSqueaker.Hosting;

namespace UniversalSqueaker;

/// <summary>The optional management entry. Hosting verifies this entry before the Kernel
/// opens the official settings. The entry does not reference Core or Kernel.</summary>
public sealed class UniversalSqueakerMod : Mod
{
    public const string PackageId = "coahuilite.universalsqueaker";
    public static UniversalSqueakerMod? Instance { get; private set; }
    private readonly SettingsWindowOwner windows;
    private readonly UsHostBinding binding;
    private int shellClosing;
    public UniversalSqueakerMod(ModContentPack content) : base(content)
    {
        binding = UsHost.Attach(content);
        windows = new SettingsWindowOwner(content.RootDir, binding);
        if (!binding.IsManaged)
        {
            // An accepted host may lack management rights while the kernel is still starting.
            UsLocatorEntry.Report(1, binding.IsAccepted ? "ManagementUnavailable:NotGranted"
                : "ManagementUnavailable:" + binding.Failure);
            return;
        }
        Instance = this;
        DiscoveryRuntime.InitializeRootSource = OfficialProfiles.Initialize;
        var harmony = new Harmony(PackageId + ".management");
        binding.RegisterManagementCleanup(() =>
        {
            DiscoveryRuntime.InitializeRootSource = null;
            OfficialProfiles.Detach();
            Instance = null;
            harmony.UnpatchAll(PackageId + ".management");
        });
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
    public override string SettingsCategory() => binding.IsManaged ? "US.SettingsCategory".Translate().ToString() : "";
    public override void DoSettingsWindowContents(Rect rect) { if (binding.IsManaged) windows.DrawShell(rect); }
    public override void WriteSettings() { if (shellClosing == 0 && binding.CanWriteSettings) DiscoveryRuntime.Kernel?.Flush(); }
    internal void BeginShellClose() => shellClosing++;
    internal void EndShellClose() => shellClosing--;
    public void OpenSettings() => TryOpenSettings();
    internal bool TryOpenSettings() => binding.IsManaged && windows.TryOpen();
    internal static bool ShowMainMenu => Instance?.binding.IsManaged == true && (DiscoveryRuntime.Kernel?.MainMenuEntry ?? true);
    internal static bool ShowOptions => Instance?.binding.IsManaged == true && (DiscoveryRuntime.Kernel?.OptionsEntry ?? true);
    internal static bool SuggestAssignment => Instance?.windows.SuggestAssignment == true;
    internal static string EntryLabel(bool mainMenu = false)
    {
        string label = (mainMenu && SuggestAssignment ? "US.Panel.EntryAssign" : "US.UI.Entry").Translate();
        if (!DiscoveryRuntime.Ready || DiscoveryRuntime.Kernel is not { } kernel) return label;
        string status = UI.FieldText.OutputLabel(kernel.EntryStatus);
        return status == "" ? label : label + (mainMenu ? " · " : "\n") + status;
    }

    internal static string EntryHint
    {
        get
        {
            string hint = (SuggestAssignment ? "US.Panel.EntryHint" : "US.Native.EntryHint").Translate();
            if (!OptionalSettingsPage.ShowShortcuts) return hint;
            return hint + "\n" + "US.Panel.Shift".Translate() + "\n" + "US.Ice.ResetGesture".Translate();
        }
    }
    internal static bool SettingsOpen => Instance?.windows.IsOpen == true;
}
