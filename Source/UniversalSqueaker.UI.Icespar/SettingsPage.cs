using ProjectCalcite.Core.Content;
using ProjectCalcite.Core.Contracts;
using ProjectCalcite.RimWorld.Api;
using ProjectCalcite.RimWorld.Defs;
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
    private ICalciteClient? client;
    private ICalciteWindowHandle? window;
    private IDisposable? frames;
    private Action<string?>? finished;
    private SettingsModel model = null!;
    public SettingsDraft? Draft => model?.Draft;
    private string layout = "";
    private bool focusRequested, closeRequested, closing, closed, disposed, invalidated;
    private WindowContentFailure contentFailure;
    private string? failure;

    public void Open(string root, IUsSettingsQueries queries, Func<SettingsCommand, SettingsResult> submit,
        Action<string?> finished)
    {
        if (!UnityData.IsInMainThread || !CalciteHost.TryGet(Package, out client))
            throw new InvalidOperationException("IcesparHostUnavailable");
        this.finished = finished;
        layout = Path.Combine(root, "1.7", "Layouts", "US_Settings.xml");
        model = new SettingsModel(queries, submit, art, () => closeRequested = true);
        client.OwnerInvalidated += Invalidated;
        frames = client.RegisterFrame(Frame);
    }

    public void Focus() => focusRequested = true;
    public void RequestClose()
    {
        closeRequested = true;
        model.Stop();
    }

    private void Frame(HostFrame tick)
    {
        bool drained = Horizon.Drain();
        if (disposed)
        {
            if (drained) ReleaseClient();
            return;
        }
        if (finished == null || client == null || closing) return;
        if (window == null)
        {
            if (closeRequested) { Finish(null); return; }
            try { Mount(tick.Context.Scope); }
            catch (Exception error) when (finished != null) { Finish("Mount:" + error.GetBaseException().GetType().Name); }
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
            if (focusRequested)
            {
                focusRequested = false;
                var result = window.Execute(WindowCommand.Focus());
                if (finished == null) return;
                if (result.Status == WindowResultStatus.StaleOwner) { Finish(null); return; }
                if (result.Status is not (WindowResultStatus.Applied or WindowResultStatus.Queued))
                    model.HostFailure(result.Status.ToString());
            }
            horizon.Align(client, window.State.ExpandedBounds);
            if (window.TryGetContentRect(out var rect)) model.Fit(rect.Width, rect.Height);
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
        // Queue a single close, then wait for Closed or invalidation, not merely Queued.
        // If Execute itself fails, the owner's Dispose releases the client and its window.
        closing = true;
        model.Stop();
        try
        {
            var result = window!.Execute(WindowCommand.Close());
            if (finished == null || result.Status is WindowResultStatus.Applied or WindowResultStatus.Queued) return;
            Finish(result.Status == WindowResultStatus.StaleOwner ? null : "Close:" + result.Status);
        }
        catch (Exception error) when (finished != null)
        {
            Finish("Close:" + error.GetBaseException().GetType().Name);
        }
    }

    private void Mount(WindowContextScope scope)
    {
        float width = Math.Min(1000f, Verse.UI.screenWidth - 24f);
        float height = Math.Min(720f, Verse.UI.screenHeight - 24f);
        var bounds = new UiRect((Verse.UI.screenWidth - width) / 2, (Verse.UI.screenHeight - height) / 2, width, height);
        var options = new CalciteWindowOptions(new(Package, "settings"), "US.SettingsCategory".Translate(),
            bounds, new(740, 510), default, BackdropKey: horizon.Mount(client!, bounds), Context: scope, Modal: true);
        var preliminary = Project([]);
        var content = CalciteHost.MeasureContent(options, preliminary);
        var compiled = UiBlueprintCompiler.Compile(Document, layout, File.ReadAllText(layout),
            SettingsModel.Schema, new(content.Width, content.Height), SettingsModel.RowSchemas, new HashSet<string>());
        if (!compiled.Succeeded)
        {
            var first = compiled.Diagnostics.FirstOrDefault();
            Finish($"Compile:{first.Source.Line}:{first.Attribute}");
            return;
        }

        var blueprint = compiled.Blueprint!;
        var styles = Project([blueprint]);
        if (CalciteHost.MeasureContent(options, styles) != content ||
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
    }

    private static StyleRegistry Project(IReadOnlyList<CompiledBlueprint> docs)
    {
        if (!EffectiveStyleProjection.TryProject(Theme, 1, docs, null, out var style, out _))
            throw new InvalidDataException("SettingsThemeUnavailable");
        return style!;
    }

    private void Changed(WindowChange change)
    {
        if (change.Kind == WindowChangeKind.Closing)
        {
            closing = true;
            model.Stop();
        }
        if (change.Kind != WindowChangeKind.Closed) return;
        closed = true;
        // Do not reopen a failed view in a different scene or on a replacement owner.
        Finish(change.CloseReason switch
        {
            WindowCloseReason.AttachFailed or WindowCloseReason.Invalid => change.CloseReason.ToString(),
            WindowCloseReason.Closed or WindowCloseReason.NativeClose or null
                when contentFailure != WindowContentFailure.None => "Content:" + contentFailure,
            _ => null
        });
    }

    private void Invalidated(OwnerInvalidation reason)
    {
        invalidated = true;
        if (!disposed) Finish(null);
        else
        {
            Horizon.Drain();
            ReleaseClient();
        }
    }

    private void Finish(string? fault)
    {
        var notify = finished;
        finished = null;
        model.Stop();
        notify?.Invoke(model.Fault ?? failure ?? fault);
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
        if (client == null) return;
        client.OwnerInvalidated -= Invalidated;
        try { frames?.Dispose(); }
        finally
        {
            client.Dispose();
            client = null;
        }
    }
}
