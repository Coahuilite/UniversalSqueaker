using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UniversalSqueaker.Bootstrap;
using UnityEngine;
using Verse;

namespace UniversalSqueaker;

/// <summary>The one active native settings surface. Only PostClose releases registration.</summary>
internal sealed class SettingsWindowOwner
{
    private BasicSettingsWindow? current;
    private static readonly FieldInfo? WindowList = AccessTools.Field(typeof(WindowStack), "windows");
    private static readonly MethodInfo? InsertWindow = AccessTools.Method(typeof(WindowStack), "InsertAtCorrectPositionInList", new[] { typeof(Window) });
    internal bool IsOpen => current != null && Find.WindowStack != null && Find.WindowStack.IsOpen(current);
    internal bool TryOpen()
    {
        var stack = Find.WindowStack;
        if (stack == null) return false;
        if (IsOpen)
        {
            try { ActivateExisting(stack, current!); }
            catch (Exception error)
            {
                UsLocatorEntry.Report(1, "BasicWindowActivationFailed:" + error.GetType().Name);
                return false;
            }
            return true;
        }
        var window = new BasicSettingsWindow(Closed);
        try
        {
            stack.Add(window);
            if (!stack.IsOpen(window)) return false;
            current = window;
            return true;
        }
        catch (Exception error) { UsLocatorEntry.Report(1, "BasicWindowOpenFailed:" + error.GetType().Name); return false; }
    }

    private static void ActivateExisting(WindowStack stack, Window window)
    {
        if (WindowList?.GetValue(stack) is List<Window> list && InsertWindow != null)
        {
            int prior = list.IndexOf(window);
            if (prior >= 0)
            {
                list.RemoveAt(prior);
                try { InsertWindow.Invoke(stack, new object[] { window }); }
                catch { if (!list.Contains(window)) list.Insert(Math.Min(prior, list.Count), window); throw; }
            }
        }
        else if (!stack.GetsInput(window))
            throw new InvalidOperationException("NativeWindowActivationUnavailable");
        // A higher-layer native confirmation retains its input ownership.
        if (stack.GetsInput(window)) stack.Notify_ManuallySetFocus(window);
    }

    private void Closed(BasicSettingsWindow window)
    {
        if (ReferenceEquals(current, window)) current = null;
    }

    internal void DrawShell(Rect rect)
    {
        Widgets.Label(new Rect(rect.x, rect.y, rect.width, 64f), "US.Basic.Mode".Translate());
        if (!DiscoveryRuntime.Ready)
            Widgets.Label(new Rect(rect.x, rect.y + 65f, rect.width, 70f), "US.Basic.Unavailable".Translate() + ": " + DiscoveryRuntime.Failure);
        if (Widgets.ButtonText(new Rect(rect.x, rect.y + 140f, Math.Min(280f, rect.width), 36f), "US.UI.Entry".Translate()))
            TryOpen();
    }
}

internal sealed class BasicSettingsWindow : Window
{
    private readonly Guid session = Guid.NewGuid();
    private readonly Action<BasicSettingsWindow> closed;
    private string selectedRace = "", selectedChild = "";
    private string closeFailure = "";
    private bool discarded;
    private bool retry;
    private Vector2 scroll;

    internal BasicSettingsWindow(Action<BasicSettingsWindow> closed)
    {
        this.closed = closed;
        doCloseX = true;
        absorbInputAroundWindow = true;
        closeOnCancel = true;
        draggable = true;
    }

    public override Vector2 InitialSize => new(680f, 650f);

    public override bool OnCloseRequest()
    {
        if (discarded || !DiscoveryRuntime.Ready || DiscoveryRuntime.Kernel == null) return true;
        bool explicitRetry = retry; retry = false;
        if (DiscoveryRuntime.Kernel.TryClose(session, explicitRetry, out closeFailure))
        {
            if (closeFailure.Length != 0) NotifyPublicationPending("US.B.PublicationPending");
            return true;
        }
        return false;
    }

    public override void PostClose()
    {
        base.PostClose();
        closed(this);
    }

    public override void DoWindowContents(Rect inRect)
    {
        float y = 0f, width = inRect.width;
        Text.Font = GameFont.Medium;
        Widgets.Label(new Rect(0f, y, width, 36f), "US.SettingsCategory".Translate());
        Text.Font = GameFont.Small;
        y += 40f;
        Widgets.Label(new Rect(0f, y, width, 54f), "US.Basic.Mode".Translate());
        y += 58f;
        var kernel = DiscoveryRuntime.Kernel;
        if (!DiscoveryRuntime.Ready || kernel == null)
        {
            Widgets.Label(new Rect(0f, y, width, 120f), "US.Basic.Unavailable".Translate() + ": " + DiscoveryRuntime.Failure);
            DrawFooter(inRect);
            return;
        }

        if (!kernel.ConfigurationReadable)
        {
            Widgets.Label(new Rect(0f, y, width, 30f), "US.Basic.ReadOnly".Translate());
            y += 36f;
        }
        float volume = kernel.Volume;
        var volumeRect = new Rect(0f, y, width, 44f);
        string volumeLabel = "US.Basic.Volume".Translate() + "  " + (int)Math.Round(volume * 100f) + "%";
        // Verse handles slider drags itself. In read-only mode don't register a drag target.
        if (kernel.ConfigurationReadable)
        {
            float next = Widgets.HorizontalSlider(volumeRect, volume, 0f, 1f, true, volumeLabel);
            if (Math.Abs(next - volume) >= .0001f) kernel.SetVolume(session, next);
        }
        else Widgets.Label(volumeRect, volumeLabel);
        y += 56f;

        var domains = kernel.Domains();
        var selected = domains.FirstOrDefault(x => x.Race == selectedRace && x.Child == selectedChild);
        if (selected == null && domains.Count > 0)
        {
            selected = domains[0]; selectedRace = selected.Race; selectedChild = selected.Child;
        }
        Widgets.Label(new Rect(0f, y, width, 28f), "US.Basic.Domain".Translate());
        y += 30f;
        if (Widgets.ButtonText(new Rect(0f, y, width, 36f), selected?.Label ?? "US.Basic.NoDomains".Translate().ToString()))
        {
            if (domains.Count > 0)
            {
                var options = domains.Select(domain => new FloatMenuOption(domain.Label + " [" + domain.Race
                    + (domain.Child == "" ? "" : "/" + domain.Child) + "]", () =>
                    { selectedRace = domain.Race; selectedChild = domain.Child; scroll = default; })).ToList();
                Find.WindowStack.Add(new FloatMenu(options));
            }
        }
        y += 46f;

        if (selected != null)
        {
            Widgets.Label(new Rect(0f, y, width, 36f), "US.Basic.Status".Translate() + " " + selected.Status);
            y += 38f;
            float bottom = closeFailure.Length == 0 ? 52f : 154f;
            var view = new Rect(0f, y, width, Math.Max(30f, inRect.height - y - bottom));
            var content = new Rect(0f, 0f, width - 20f, Math.Max(view.height - 1f, selected.Packs.Count * 38f + 8f));
            Widgets.BeginScrollView(view, ref scroll, content);
            float rowY = 4f;
            foreach (var pack in selected.Packs)
            {
                bool value = pack.Selected;
                bool editable = kernel.ConfigurationReadable && selected.Editable && pack.Available;
                Widgets.CheckboxLabeled(new Rect(6f, rowY, content.width - 12f, 32f),
                    pack.Label + (pack.Available ? "" : "  (" + "US.Basic.Missing".Translate() + ")"), ref value, disabled: !editable);
                if (editable && value != pack.Selected)
                    kernel.SetPack(session, selected.Race, selected.Child, pack.Key, value);
                rowY += 38f;
            }
            Widgets.EndScrollView();
        }
        DrawFooter(inRect);
    }

    private void DrawFooter(Rect rect)
    {
        if (closeFailure.Length == 0)
        {
            if (Widgets.ButtonText(new Rect(rect.width - 145f, rect.height - 42f, 145f, 36f), "US.Basic.Close".Translate()))
                Close();
            return;
        }

        float y = rect.height - 148f;
        Widgets.Label(new Rect(0f, y, rect.width, 40f), "US.Basic.CloseFailed".Translate() + ": " + closeFailure);
        Widgets.Label(new Rect(0f, y + 43f, rect.width, 54f), "US.Basic.DiscardWarning".Translate());
        if (Widgets.ButtonText(new Rect(0f, rect.height - 42f, 145f, 36f), "US.Basic.Retry".Translate()))
        {
            retry = true; Close();
        }
        if (Widgets.ButtonText(new Rect(155f, rect.height - 42f, rect.width - 155f, 36f), "US.Basic.Discard".Translate()))
        {
            if (DiscoveryRuntime.Kernel == null || DiscoveryRuntime.Kernel.TryDiscard(session, out closeFailure))
            {
                discarded = true;
                if (closeFailure.Length != 0) NotifyPublicationPending("US.Basic.DiscardPublicationPending");
                Close();
            }
        }
    }

    private static void NotifyPublicationPending(string key)
    {
        try { Messages.Message(key.Translate(), MessageTypeDefOf.RejectInput, false); }
        catch (Exception error) { UsLocatorEntry.Report(1, "PublicationNoticeFailed:" + error.GetType().Name); }
    }
}
