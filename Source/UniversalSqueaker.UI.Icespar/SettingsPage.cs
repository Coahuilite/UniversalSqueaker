using Icespar.Core.Content;
using Icespar.Core.Contracts;
using Icespar.RimWorld.Api;
using Icespar.RimWorld.Defs;
using Verse;

namespace UniversalSqueaker.UI.Icespar;

// Loaded only for an explicit settings request on the game thread. No Mod, automatic opener,
// global callback or game input patch is needed. Only an in-flight texture can outlive the window.
internal sealed class SettingsPage : IUsSettingsPage
{
    private const string Package = "coahuilite.universalsqueaker";
    private const string Document = Package + ":settings";
    private const string Theme = "US_RadioTheme";
    private readonly RadioArt art = new();
    private readonly Horizon horizon = new();
    private IUiClient? client;
    private IUiWindowHandle? window;
    private IDisposable? frames;
    private Action<SettingsPageExit, string?>? finished;
    private Func<SettingsClose, string?> prepareClose = null!;
    private WindowCloseRequest? pending;
    private bool saveTypedNumber;
    private SettingsClose intent;
    private bool transfer, resetRequested;
    private WindowCommandReceipt? resetReceipt;
    private SettingsModel model = null!;
    public SettingsDraft? Draft => model?.Draft;
    private string layout = "";
    private bool focusRequested, closeRequested, closing, closed, disposed, invalidated;
    private WindowContentFailure contentFailure;
    private string? failure;

    public void Open(string root, IUsSettingsQueries queries, Func<SettingsCommand, SettingsResult> submit,
        Func<SettingsClose, string?> prepareClose, Action<SettingsPageExit, string?> finished)
    {
        if (!UnityData.IsInMainThread || !IcesparHost.TryGet(Package, out client))
            throw new InvalidOperationException("IcesparHostUnavailable");
        this.finished = finished;
        this.prepareClose = prepareClose;
        // Remember the launcher gesture here. The first mounted frame runs after the click.
        resetRequested = UnityEngine.Event.current?.control == true;
        layout = Path.Combine(root, "1.7", "Layouts", "US_Settings.xml");
        model = new SettingsModel(queries, submit, art, QueueClose, () => resetRequested = true);
        client.OwnerInvalidated += Invalidated;
        frames = client.RegisterFrame(Frame);
    }

    public void Focus() => focusRequested = true;
    public void RequestClose() => QueueClose(SettingsClose.Save, toNative: true);

    private void QueueClose(SettingsClose choice, bool toNative = false)
    {
        if (closeRequested || closing || pending != null || finished == null) return;
        intent = choice;
        transfer = toNative;
        closeRequested = true;
    }

    private bool Faulted => failure != null || model.Fault != null || contentFailure != WindowContentFailure.None;

    private WindowCloseDecision Guard(WindowCloseRequest request)
    {
        if (Faulted) return WindowCloseDecision.Allow;
        if (pending != null || !ReferenceEquals(request.Window, window)) return WindowCloseDecision.Deny;
        if (request.Origin != WindowCloseOrigin.Command)
        {
            intent = SettingsClose.Save;
            transfer = false;
        }
        closeRequested = false;
        if (!transfer && model.CancelInner(request))
            return WindowCloseDecision.Deny;

        // Resolve this request only, outside the input callback. Live writes
        // already accepted by the model must not be re-issued as commands.
        pending = request;
        saveTypedNumber = request.Origin == WindowCloseOrigin.TitleBar &&
            string.IsNullOrEmpty(UnityEngine.Input.compositionString);
        model.Stop();
        return WindowCloseDecision.Defer;
    }

    private void ResolveClose(WindowCloseRequest request)
    {
        if (!request.IsPending || !ReferenceEquals(window, request.Window))
        {
            CancelClose("EditsChanged");
            return;
        }
        bool allow = false;
        try
        {
            if (model.PrepareEdits(request, intent, transfer, saveTypedNumber))
            {
                string? reason = transfer ? null : prepareClose(intent);
                allow = reason == null;
                if (reason != null) model.SaveFailed(reason);
            }
        }
        catch (Exception error)
        {
            model.HostFailure("Save:" + error.GetBaseException().GetType().Name);
        }
        pending = null;
        closing = true;
        if (!request.TryResolve(allow) && finished != null && closing) CancelClose("CloseFailed");
    }

    private void CancelClose(string? reason)
    {
        pending = null;
        closeRequested = transfer = closing = false;
        intent = SettingsClose.Save;
        model.Resume(reason);
    }

    private void Frame(HostFrame tick)
    {
        bool drained = Horizon.Drain();
        if (disposed)
        {
            if (drained) ReleaseClient();
            return;
        }
        if (finished == null || client == null || closing && pending == null) return;
        if (window == null)
        {
            if (closeRequested) { Finish(null, SettingsPageExit.Transfer); return; }
            try { Mount(tick.Context.Scope); }
            catch (Exception error) when (finished != null) { Finish("Mount:" + error.GetBaseException().GetType().Name); }
            return;
        }
        if (pending is { } request)
        {
            ResolveClose(request);
            return;
        }
        if (closeRequested || model.Fault != null)
        {
            CloseAtHostFrame();
            return;
        }
        try
        {
            // Queued, folded or waiting for a shader is not a broken page. A reported
            // failure can clear on the next successful draw; keep it until this handle closes.
            var reported = window.ContentFailure;
            if (reported is WindowContentFailure.Update or WindowContentFailure.Draw)
            {
                contentFailure = reported;
                CloseAtHostFrame();
                return;
            }
            if (resetRequested && resetReceipt == null)
            {
                resetRequested = false;
                resetReceipt = window.ExecuteTracked(WindowCommand.ResetBounds());
                if (resetReceipt.IsPending) model.AcknowledgeReset(false);
            }
            if (resetReceipt is { IsPending: false } completed)
            {
                resetReceipt = null;
                var reset = completed.Result;
                if (reset.Status == WindowResultStatus.Applied) model.AcknowledgeReset(true);
                else model.HostFailure(reset.Reason ?? reset.Status.ToString());
            }
            if (focusRequested)
            {
                focusRequested = false;
                var result = window.Execute(WindowCommand.Focus());
                if (finished == null) return;
                if (result.Status == WindowResultStatus.StaleOwner) { Finish(null, SettingsPageExit.Interrupted); return; }
                if (result.Status is not (WindowResultStatus.Applied or WindowResultStatus.Queued))
                    model.HostFailure(result.Status.ToString());
            }
            horizon.Align(client, window.State.ExpandedBounds);
            if (window.TryGetContentRect(out var rect))
            {
                model.ObserveList();
                model.Fit(rect.Width, rect.Height);
            }
            model.Refresh();
        }
        catch (Exception error) when (finished != null)
        {
            failure = "Frame:" + error.GetBaseException().GetType().Name;
            CloseAtHostFrame();
        }
    }

    private void CloseAtHostFrame()
    {
        closeRequested = false;
        closing = true;
        if (Faulted) model.Stop();
        try
        {
            var result = window!.Execute(WindowCommand.Close());
            if (finished == null || !closing || pending != null ||
                result.Status is WindowResultStatus.Applied or WindowResultStatus.Queued) return;
            if (result.Status == WindowResultStatus.StaleOwner) Finish(null, SettingsPageExit.Interrupted);
            else if (Faulted) Finish("Close:" + result.Status);
            else CancelClose(result.Reason ?? result.Status.ToString());
        }
        catch (Exception error) when (finished != null)
        {
            if (Faulted) Finish("Close:" + error.GetBaseException().GetType().Name);
            else CancelClose("CloseFailed");
        }
    }

    private void Mount(WindowContextScope scope)
    {
        float width = Math.Min(1000f, Verse.UI.screenWidth - 24f);
        float height = Math.Min(720f, Verse.UI.screenHeight - 24f);
        var bounds = new UiRect((Verse.UI.screenWidth - width) / 2, (Verse.UI.screenHeight - height) / 2, width, height);
        var options = new IcesparWindowOptions(new(Package, "settings"), "US.SettingsCategory".Translate(),
            bounds, new(740, 510), new UiWindowPolicy { Persist = true, LiveMove = model.MoveWholeWindow },
            BackdropKey: horizon.Mount(client!, bounds), Context: scope, Modal: true) { CloseGuard = Guard };
        var preliminary = Project([]);
        var content = IcesparHost.MeasureContent(options, preliminary);
        var compiled = UiBlueprintCompiler.Compile(Document, layout, File.ReadAllText(layout),
            SettingsModel.Schema, new(content.Width, content.Height), model.RowSchemas, new HashSet<string>());
        if (!compiled.Succeeded)
        {
            var first = compiled.Diagnostics.FirstOrDefault();
            Finish($"Compile:{first.Source.Line}:{first.Attribute}");
            return;
        }

        var blueprint = compiled.Blueprint!;
        var styles = Project([blueprint]);
        if (IcesparHost.MeasureContent(options, styles) != content ||
            styles.DefaultEnvironment != preliminary.DefaultEnvironment ||
            !UiStyleResolver.ResolveDetailed(blueprint, styles, out _).Succeeded)
        {
            Finish("InvalidSettingsStyle");
            return;
        }
        model.Fit(content.Width, content.Height);
        art.Register(client!);
        var result = client!.Windows.Open(blueprint, model, styles, options, out var handle);
        if (handle == null || result.Status is not (WindowResultStatus.Applied or WindowResultStatus.Queued))
        {
            Finish("Open:" + result.Status);
            return;
        }
        window = handle;
        window.Changed += Changed;
        model.Window = handle;
    }

    private static StyleRegistry Project(IReadOnlyList<CompiledBlueprint> docs)
    {
        if (!EffectiveStyleProjection.TryProject(Theme, 1, docs, null, out var style, out _))
            throw new InvalidDataException("SettingsThemeUnavailable");
        return style!;
    }

    private void Changed(WindowChange change)
    {
        if (change.Kind == WindowChangeKind.CloseCancelled)
        {
            if (pending?.IsPending == true) return;
            CancelClose(change.Reason);
            return;
        }
        if (change.Kind == WindowChangeKind.Closing)
        {
            closing = true;
            model.Stop();
        }
        if (change.Kind != WindowChangeKind.Closed) return;
        closed = true;
        // Closed can arrive while Busy, before another client frame or invalidation
        // callback. A detached client cannot drain images; a scene change alone can.
        if (change.CloseReason is WindowCloseReason.ClientDisposed or WindowCloseReason.OwnerLost)
            invalidated = true;
        // Do not reopen a failed view in a different scene or on a replacement owner.
        if (change.CloseReason is WindowCloseReason.ContextChanged or WindowCloseReason.OwnerLost
            or WindowCloseReason.ClientDisposed)
            Finish(null, SettingsPageExit.Interrupted);
        else if (change.CloseReason is WindowCloseReason.AttachFailed or WindowCloseReason.Invalid)
            Finish(change.CloseReason.ToString());
        else Finish(contentFailure != WindowContentFailure.None ? "Content:" + contentFailure : null,
            transfer ? SettingsPageExit.Transfer : intent == SettingsClose.Discard
                ? SettingsPageExit.Discarded : SettingsPageExit.Closed);
    }

    private void Invalidated(OwnerInvalidation reason)
    {
        invalidated = true;
        if (!disposed) Finish(null, SettingsPageExit.Interrupted);
        else
        {
            Horizon.Drain();
            ReleaseClient();
        }
    }

    private void Finish(string? fault, SettingsPageExit exit = SettingsPageExit.Closed)
    {
        var notify = finished;
        finished = null;
        model.Stop();
        pending = null;
        model.Window = null;
        notify?.Invoke(exit, exit == SettingsPageExit.Interrupted ? null : model.Fault ?? failure ?? fault);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        finished = null;
        model?.Stop();
        try
        {
            if (window != null) window.Changed -= Changed;
            art.Dispose();
        }
        finally
        {
            try { horizon.Dispose(); }
            finally
            {
                // A normal close can leave work in flight. Keep the existing frame
                // callback just long enough to retire it. Never hold a failed window.
                if (Horizon.Drain() || invalidated || !closed)
                    ReleaseClient();
            }
        }
    }

    private void ReleaseClient()
    {
        if (client is not { } previous) return;
        client = null;
        previous.OwnerInvalidated -= Invalidated;
        try { frames?.Dispose(); }
        finally
        {
            frames = null;
            previous.Dispose();
        }
    }
}
