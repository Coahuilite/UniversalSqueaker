using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UniversalSqueaker.Hosting;
using UniversalSqueaker.UI;
using UnityEngine;
using Verse;

namespace UniversalSqueaker;

/// <summary>One session, either a managed panel or a native editor, never one behind the other.</summary>
internal sealed partial class SettingsWindowOwner(string root, UsHostBinding binding, OfficialProduct? product)
{
    internal void ShowAbout() => Find.WindowStack.Add(new AboutWindow(root, binding, session));

    private SettingsWindow? current;
    private IUsSettingsPage? panel;
    private WindowStack? transferTo;
    private IUsRuntimeSettings? session;
    internal NumberEditor Numbers { get; } = new();
    private string? closeFailure;
    private bool? suggestAssignment;
    private static readonly FieldInfo? WindowList = AccessTools.Field(typeof(WindowStack), "windows");
    private static readonly MethodInfo? InsertWindow = AccessTools.Method(typeof(WindowStack), "InsertAtCorrectPositionInList", new[] { typeof(Window) });
    internal bool IsOpen => ReplacementOpen || panel != null || current != null && Find.WindowStack?.IsOpen(current) == true;
    // One quiet invitation on the existing launchers. Don't create a session to draw a menu.
    internal bool SuggestAssignment => product?.IsReady == true && !IsOpen &&
        (suggestAssignment ??= product.SuggestPackAssignment);
    internal string Failure => product?.Failure ?? binding.Failure;
    internal bool RestartRequired => Failure.StartsWith("HostInactive", StringComparison.Ordinal);
    internal string FailureMessage => RestartRequired ? "US.Basic.RestartAfterReload".Translate() + " · " + Failure
        : (product?.ViewUnavailable == true
        ? "US.Basic.ViewUnavailable".Translate() : "US.Basic.Unavailable".Translate()) + " · " + Failure;
    internal void RetryInitialization() => product?.Retry();
    internal IUsRuntimeSettings? Session => session ??= product?.IsReady == true
        ? product.OpenSettings(Guid.NewGuid()) : null;
    internal bool Owns(SettingsWindow window) => ReferenceEquals(current, window);
    internal string? ReadCloseFailure()
    {
        // Maintenance may have completed the write after Close was refused. Another
        // caller's pending edit is not a reason to offer to discard this window's data.
        if (closeFailure != null && session?.HasPendingEdits != true) closeFailure = null;
        return closeFailure;
    }

    internal bool TryOpen()
    {
        if (launching) return true;
        var stack = Find.WindowStack;
        if (stack == null) return false;
        if (IsOpen)
        {
            try
            {
                if (ReplacementOpen) ActivateExisting(stack, replacement!.Window);
                else if (panel != null && Selector.ShiftIsHeld)
                {
                    // Keep the same editor. Don't put a second modal above a queued close.
                    transferTo = stack;
                    panel.RequestClose();
                }
                else if (panel != null) panel.Focus();
                else ActivateExisting(stack, current!);
            }
            catch (Exception error)
            {
                SqueakLog.NativeEntryUnavailable("SettingsWindowActivationFailed:" + error.GetType().Name);
                // Do not let a focus failure open a second mod settings shell.
                return true;
            }
            return true;
        }
        // A replacement stack may have dropped the native window without PostClose.
        if (current != null) Closed(current);
        replacement = null;
        // A provider can attach a window and later fail to draw it without reporting a close.
        // Let the player bypass it from every original launcher, without changing preferences.
        if (Idle && !Selector.ShiftIsHeld && product?.IsReady == true)
        {
            if (manager != null) return OpenReplacement();
            var editor = Session!;
            string stage = "Resolve";
            try
            {
                var assets = Path.Combine(root, "1.7");
                var type = OptionalSettingsPage.Resolve(assets);
                if (type == null) return OpenNative();
                stage = "Open";
                var next = (IUsSettingsPage)Activator.CreateInstance(type, nonPublic: true)!;
                panel = next;
                next.Open(assets, editor, command => ReferenceEquals(next, panel) ? editor.Execute(command)
                    : new SettingsResult(SettingsOutcome.Rejected, "SettingsPageClosed"),
                    intent => ReferenceEquals(next, panel) ? editor.PrepareClose(intent) : "SettingsPageClosed",
                    (exit, fault) => Finished(next, exit, fault));
                return IsOpen;
            }
            catch (Exception error)
            {
                var cause = error.GetBaseException();
                // Only fixed diagnostic codes cross the optional UI boundary.
                string? providerFailure = cause switch
                {
                    InvalidOperationException { Message: "IcesparProviderConflict" } => "IcesparProviderConflict",
                    InvalidOperationException { Message: "IcesparHostUnavailable" } => "IcesparHostUnavailable",
                    TypeLoadException or MissingMemberException => "IcesparApiUnavailable",
                    System.IO.FileLoadException load when IsIcespar(load.FileName) => "IcesparApiUnavailable",
                    System.IO.FileNotFoundException missing when IsIcespar(missing.FileName) => "IcesparApiUnavailable",
                    _ => null
                };
                SqueakLog.NativeEntryUnavailable("SettingsPageUnavailable:" + cause.GetType().Name + ":" + (providerFailure ?? stage));
                ReleasePanel();
                return OpenNative(providerFailure == null ? "US.Panel.Recovered" : "US.Panel.IcesparUnavailable");
            }
        }
        return OpenNative();
    }

    private static bool IsIcespar(string? assembly) => assembly?.StartsWith("Icespar.", StringComparison.Ordinal) == true;

    private bool OpenNative(string? noticeKey = null)
    {
        var stack = Find.WindowStack;
        if (stack == null) return false;
        var window = new SettingsWindow(this, noticeKey);
        try
        {
            stack.Add(window);
            if (!stack.IsOpen(window)) return false;
            current = window;
            return true;
        }
        catch (Exception error) { SqueakLog.NativeEntryUnavailable("SettingsWindowOpenFailed:" + error.GetType().Name); return false; }
    }

    private void Finished(IUsSettingsPage sender, SettingsPageExit exit, string? fault)
    {
        if (!ReferenceEquals(panel, sender)) return;
        bool useBasic = exit == SettingsPageExit.Transfer && transferTo != null && ReferenceEquals(transferTo, Find.WindowStack);
        Numbers.Recover(sender.Draft);
        ReleasePanel();
        if (fault != null || useBasic)
        {
            if (fault != null) SqueakLog.NativeEntryUnavailable("SettingsPageFailed:" + fault);
            OpenNative(fault == null ? null : "US.Panel.Recovered");
        }
        else if (exit is SettingsPageExit.Interrupted or SettingsPageExit.Transfer)
        {
            // No new modal in a replacement scene. Keep any unconfirmed text
            // for the next explicit entry and let ordinary persistence continue.
            if (Numbers.Draft == null && session?.HasPendingEdits != true) TryClose(SettingsClose.Save);
        }
        else if (!TryClose(exit == SettingsPageExit.Discarded ? SettingsClose.Discard : SettingsClose.Save))
            OpenNative();
    }

    internal bool ResolveDraft(bool explicitApply = false) =>
        Numbers.Draft == null || session != null && Numbers.Resolve(session.Execute, explicitApply);

    private void ReleasePanel()
    {
        var previous = panel;
        panel = null;
        transferTo = null;
        try { previous?.Dispose(); }
        catch (Exception error) { SqueakLog.NativeEntryUnavailable("SettingsPageReleaseFailed:" + error.GetType().Name); }
    }

    internal bool TryClose(SettingsClose request)
    {
        if (!ResolveDraft()) return false;
        if (session == null) return true;
        var result = session.Close(request);
        if (!result.Closed)
        {
            closeFailure = result.Failure;
            return false;
        }
        // A queued mount alone says nothing about reaching the editor.
        suggestAssignment = false;
        session = null;
        closeFailure = null;
        if (result.PublicationPending)
        {
            string key = request == SettingsClose.Discard ? "US.Basic.DiscardPublicationPending" : "US.B.PublicationPending";
            try { Messages.Message(key.Translate(), MessageTypeDefOf.RejectInput, false); }
            catch (Exception error) { SqueakLog.NativeEntryUnavailable("PublicationNoticeFailed:" + error.GetType().Name); }
        }
        return true;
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

    internal void Closed(SettingsWindow window)
    {
        if (!ReferenceEquals(current, window)) return;
        current = null;
        Numbers.Recover(Numbers.Draft);
    }

    internal void DrawShell(Rect rect)
    {
        Widgets.Label(new Rect(rect.x, rect.y, rect.width, 64f), "US.Settings.Shell.Title".Translate());
        if (product?.IsReady != true)
            Widgets.Label(new Rect(rect.x, rect.y + 65f, rect.width, 70f), FailureMessage);
        if (Widgets.ButtonText(new Rect(rect.x, rect.y + 140f, Math.Min(280f, rect.width), 44f), UniversalSqueakerMod.EntryLabel()))
            TryOpen();
    }
}
