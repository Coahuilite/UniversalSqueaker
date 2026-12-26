using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;
using Playback = System.Func<string, bool?, (string Status, bool? Enabled, string Detail)>;

namespace Example.SwitchManager;

public sealed class SwitchManager : Mod
{
    private delegate (Func<Window, Playback?> Open, Func<bool> Release)? Acquire(string id, int major, Action show);
    private (Func<Window, Playback?> Open, Func<bool> Release)? lease;

    public SwitchManager(ModContentPack content) : base(content) => LongEventHandler.ExecuteWhenFinished(Register);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Register()
    {
        var entries = LoadedModManager.RunningMods
            .Where(pack => string.Equals(pack.PackageIdPlayerFacing, "coahuilite.universalsqueaker",
                StringComparison.OrdinalIgnoreCase))
            .SelectMany(pack => pack.assemblies.loadedAssemblies)
            .Select(assembly => assembly.GetType("UniversalSqueaker.UniversalSqueakerMod"))
            .OfType<Type>().ToArray();
        if (entries.Length != 1) return;
        var entry = entries[0];
        if (entry.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) is not Mod mod)
            return;
        var method = entry.GetMethod("AcquirePresentation", new[] { typeof(string), typeof(int), typeof(Action) });
        if (method == null || method.ReturnType != typeof(Acquire).GetMethod("Invoke")!.ReturnType) return;
        lease = method.CreateDelegate<Acquire>(mod)("us.playback", 1, Show);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Show()
    {
        if (lease is not { } manager) return;
        var window = new PlaybackWindow();
        Find.WindowStack.Add(window);
        if (!Find.WindowStack.IsOpen(window)) return;
        window.Connect(manager.Open(window));
    }

    // The product refuses handoff while edits or a live window still belong to this manager.
    [MethodImpl(MethodImplOptions.NoInlining)]
    public bool Release()
    {
        if (lease is not { } manager || !manager.Release()) return false;
        lease = null;
        return true;
    }
}

internal sealed class PlaybackWindow : Window
{
    private Playback? edit;
    private string? error;

    internal PlaybackWindow()
    {
        layer = WindowLayer.Dialog;
        doCloseX = true;
        closeOnCancel = true;
        forcePause = true;
        absorbInputAroundWindow = true;
    }

    internal void Connect(Playback? editor)
    {
        edit = editor;
        if (edit == null) Close();
    }

    public override Vector2 InitialSize => new(466f, 222f);

    public override bool OnCloseRequest()
    {
        if (edit == null) return true;
        var receipt = edit("close", null);
        if (receipt.Status != "Closed" && receipt.Detail != "PresentationExpired")
        {
            error = receipt.Detail;
            return false;
        }
        edit = null;
        return true;
    }

    public override void DoWindowContents(Rect rect)
    {
        if (edit == null) return;
        var state = edit("read", null);
        Widgets.Label(new Rect(0, 0, rect.width - 32f, 32f), "US.SettingsCategory".Translate());
        if (state.Enabled is not { } enabled)
        {
            Widgets.Label(new Rect(0, 44f, rect.width, 68f), state.Detail);
            return;
        }
        var row = new Rect(0, 40f, rect.width, 36f);
        Widgets.Label(row, "US.Panel.Playback".Translate());
        Widgets.CheckboxDraw(row.xMax - 30f, row.y + 3f, enabled, false, 24f);
        if (Widgets.ButtonInvisible(row))
        {
            var change = edit("set", !enabled);
            state = change.Status == "Queued" ? edit("save", null) : change;
            error = state.Status == "Rejected" ? state.Detail : null;
        }

        bool failed = error != null || state.Status == "Failed";
        bool pending = state.Detail == "PublicationPending";
        string note = failed ? error ?? state.Detail : pending
            ? "US.Panel.Applying".Translate().ToString() : "US.Native.Autosave".Translate().ToString();
        Widgets.Label(new Rect(0, 84f, rect.width, 46f), note);
        if (!failed && !pending) return;
        if (Widgets.ButtonText(new Rect(0, 140f, 142f, 34f), "US.Basic.Retry".Translate()))
        {
            var result = edit("retry", null);
            error = result.Status == "Rejected" ? result.Detail : null;
        }
        if (failed && !pending && Widgets.ButtonText(new Rect(rect.width - 248f, 140f, 248f, 34f), "US.Basic.Discard".Translate()))
        {
            var result = edit("discard", null);
            if (result.Status == "Rejected") error = result.Detail;
            else Close();
        }
    }
}
