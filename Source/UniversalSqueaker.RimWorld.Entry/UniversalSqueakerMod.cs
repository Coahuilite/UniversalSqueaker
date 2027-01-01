using System;
using HarmonyLib;
using UnityEngine;
using Verse;
using UniversalSqueaker.Hosting;

namespace UniversalSqueaker;

/// <summary>The official product owns its settings, editor and launchers.</summary>
public sealed class UniversalSqueakerMod : Mod
{
    public const string PackageId = "coahuilite.universalsqueaker";
    public static UniversalSqueakerMod? Instance { get; private set; }
    private readonly SettingsWindowOwner windows;
    private readonly OfficialProduct? product;
    private bool Active => product != null && ReferenceEquals(product, OfficialProduct.Instance) && ReferenceEquals(Instance, this);
    private int shellClosing;
    public UniversalSqueakerMod(ModContentPack content) : base(content)
    {
        var binding = UsHost.Attach(content);
        product = OfficialProduct.Start(content, binding);
        windows = new SettingsWindowOwner(content.RootDir, binding, product);
        if (product == null) return;
        Instance = this;
        var harmony = new Harmony(PackageId + ".management");
        // One optional native entry can drift without disabling the other entries or the
        // no-extra-write fallback shell close. Each processor owns only its own class.
        foreach (var patch in new[] { typeof(Patch_BasicSettingsShellClose),
            typeof(Patch_RedirectModSettingsWindow), typeof(Patch_USMainMenuEntry), typeof(Patch_USOptionsEntry) })
        {
            try { harmony.CreateClassProcessor(patch).Patch(); }
            catch (Exception error)
            {
                SqueakLog.NativeEntryUnavailable("NativeSettingsEntryUnavailable:" + patch.Name + ":" + error.GetType().Name);
            }
        }
    }
    public override string SettingsCategory() => Active ? "US.SettingsCategory".Translate().ToString() : "";
    public override void DoSettingsWindowContents(Rect rect) { if (Active) windows.DrawShell(rect); }
    public override void WriteSettings() { if (shellClosing == 0 && Active) product!.Flush(); }
    internal void BeginShellClose() => shellClosing++;
    internal void EndShellClose() => shellClosing--;
    public void OpenSettings() => TryOpenSettings();
    internal bool TryOpenSettings() => Active && windows.TryOpen();
    internal static bool ShowMainMenu => Instance is { Active: true } mod && mod.product!.MainMenuEntry;
    internal static bool ShowOptions => Instance is { Active: true } mod && mod.product!.OptionsEntry;
    internal static bool SuggestAssignment => Instance?.windows.SuggestAssignment == true;
    internal static string EntryLabel(bool mainMenu = false)
    {
        string label = (!mainMenu ? "US.UI.Entry"
            : SuggestAssignment ? "US.Panel.EntryAssign" : "US.SettingsCategory").Translate();
        if (Instance?.product is not { IsReady: true } current) return label;
        string status = UI.FieldText.OutputLabel(current.EntryStatus);
        return status == "" ? label : label + "\n" + status;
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
