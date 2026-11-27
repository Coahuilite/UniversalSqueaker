using System.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using FerriteLib.UiKit.Kernel;
using UnityEngine;
using Verse;

namespace UniversalSqueaker.UI;

/// <summary>
/// Production implementation of <see cref="IUsKernelSettingsSource"/>. It owns one per-window
/// <see cref="VoicePacksPageState"/> (created by the settings window and passed in), builds the
/// read-only view once per Unity frame, and routes every typed write to the existing business
/// surface (<see cref="GameSettings"/> and the typed
/// <see cref="VoicePacksPageModel"/> facade).
/// </summary>
public sealed partial class UsKernelSettingsSource : IUsKernelSettingsSource, IUsSettingsEntrySource, IUsActivitySettingsSource, IUsGlobalVolumeSettingsSource,
    IUsBehaviorFieldSource, IUsBehaviorDisplayObservationSource, IUsBehaviorActionExpansion
{
    private readonly GameSettings settings;
    private readonly VerseUiImages? images;
    private readonly Dictionary<Texture2D, UiImage> imageRefs = new();
    private readonly VoicePacksPageState state;
    private VoicePacksViewState? cachedView;
    private Func<int>? revisionSource;
    private int cachedRevision = -1;
    private long cachedConfiguration = -1;
    private Authoring.DefinitionCatalog? cachedDefinitions;
    private UsResponsePolicy? cachedPolicy, observedPolicy;
    private bool uiCostActive;
    private Action<Func<string>> uiCostTrace = SqueakLog.LayoutTrace;
    private long uiViewReads, uiViewBuilds, uiViewTicks, uiViewMaxTicks, uiCreateTicks;
    private long uiCostStarted, uiVolumeRequests, uiVolumeChanges, uiVolumeTicks, uiVolumeMaxTicks, uiExpansions;
    private double uiLastVolumeMs, uiLastExpansionMs;

    // Armed only by an explicitly requested, per-window diagnostic sample. No object labels/values.
    internal void BeginUiCostSample(long creationTicks, Action<Func<string>>? output = null)
    {
        uiViewReads = uiViewBuilds = uiViewTicks = uiViewMaxTicks = 0;
        uiCostActive = true;
        uiCostTrace = output ?? SqueakLog.LayoutTrace;
        uiCreateTicks = creationTicks;
        uiCostStarted = Stopwatch.GetTimestamp();
        uiVolumeRequests = uiVolumeChanges = uiVolumeTicks = uiVolumeMaxTicks = uiExpansions = 0;
        uiLastVolumeMs = uiLastExpansionMs = -1;
    }

    internal void EndUiCostSample(int passes, bool partial)
    {
        if (!uiCostActive) return;
        uiCostActive = false;
        double Milliseconds(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;
        uiCostTrace(() => string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "UI.cost passes={0} partial={1} create_ms={2} view_reads={3} view_builds={4} view_total_ms={5:F3} view_max_ms={6:F3}",
            passes, partial, uiCreateTicks < 0 ? "NotCaptured" : Milliseconds(uiCreateTicks).ToString("F3", System.Globalization.CultureInfo.InvariantCulture), uiViewReads, uiViewBuilds,
            Milliseconds(uiViewTicks), Milliseconds(uiViewMaxTicks)));
        uiCostTrace(() => string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "UI.cost operations volume_requests={0} volume_changes={1} volume_write_total_ms={2:F3} volume_write_max_ms={3:F3} last_volume_ms={4:F3} expansions={5} last_expansion_ms={6:F3}",
            uiVolumeRequests, uiVolumeChanges, Milliseconds(uiVolumeTicks), Milliseconds(uiVolumeMaxTicks), uiLastVolumeMs, uiExpansions, uiLastExpansionMs));
        uiCostTrace = SqueakLog.LayoutTrace;
    }

    public UsKernelSettingsSource(GameSettings settings, VerseUiImages? images = null)
    {
        this.settings = settings ?? throw new System.ArgumentNullException(nameof(settings));
        this.images = images;
        state = new VoicePacksPageState();
        // CORRECTIONS-R1 topic 3: the teaching opens/collapses as a PERSISTED UI preference.
        // The page state mirrors the setting on construction; audio runtime is never notified - the
        // setting lives nowhere on the routing side, and the setter path only queues persistence.
        state.IntroOpen = !settings.uiIntroCollapsed;
    }

    public VoicePacksPageState ViewState => state;
    public bool MainMenuEntryVisible => settings.showMainMenuEntry;
    public bool OptionsEntryVisible => settings.showOptionsEntry;
    public void SetMainMenuEntryVisible(bool visible) => settings.SetMainMenuEntry(visible);
    public void SetOptionsEntryVisible(bool visible) => settings.SetOptionsEntry(visible);

    /// <summary>
    /// Wires the view cache to the Host session's content revision - the SAME clock the layout cache
    /// invalidates on. Caching by <c>Time.frameCount</c> instead let a write that happens in a frame's
    /// popup pass bump the layout revision and re-arrange against this frame's still-stale view, while
    /// the next frame's fresh view drew into that stale snapshot: content and geometry disagreed until
    /// the next bump (the 2026-09-04 "filter misaligns until a workspace switch" report). Until a
    /// source is attached (no Host yet) the frame clock remains the fallback.
    /// </summary>
    public void AttachRevisionSource(Func<int> revision)
    {
        revisionSource = revision ?? throw new System.ArgumentNullException(nameof(revision));
        cachedRevision = -1;
    }

    public VoicePacksViewState BuildView()
    {
        long started = uiCostActive ? Stopwatch.GetTimestamp() : 0;
        if (uiCostActive) uiViewReads++;
        try
        {
            if (capturingBehaviorDisplay && capturedBehaviorView != null) return capturedBehaviorView;
            int revision = revisionSource != null ? revisionSource() : Time.frameCount;
            long configuration = settings.CaptureBehaviorConfiguration().Id;
            var policy = SqueakerRuntime.CurrentPolicy;
            if (cachedView == null || revision != cachedRevision || configuration != cachedConfiguration
#if US_RW17
                || state.FallbackMemo != null && !state.FallbackMemo.Current(state)
#endif
                || !ReferenceEquals(cachedDefinitions, SqueakerRuntime.Definitions) || !ReferenceEquals(cachedPolicy, policy))
            {
                if (uiCostActive) uiViewBuilds++;
                cachedView = VoicePacksPageModel.BuildView(settings, SqueakXenotypeCatalog.Current, state, ImageOf);
                cachedRevision = revision;
                cachedConfiguration = configuration;
                cachedDefinitions = SqueakerRuntime.Definitions;
                cachedPolicy = policy;
            }

            if (capturingBehaviorDisplay) capturedBehaviorView = cachedView;
            return cachedView;
        }
#if US_RW17
        catch
        {
            // Retain the business last-good view and original exception; revoke only memo credentials.
            state.FallbackMemo?.Invalidate();
            throw;
        }
#endif
        finally
        {
            if (uiCostActive)
            {
                long ticks = Stopwatch.GetTimestamp() - started;
                uiViewTicks += ticks;
                uiViewMaxTicks = Math.Max(uiViewMaxTicks, ticks);
            }
        }
    }

    // Native image references belong to the enclosing window execution, never to the core/view.
    private UiImage ImageOf(Texture2D? texture)
    {
        if (texture == null || images == null) return default;
        if (!imageRefs.TryGetValue(texture, out UiImage image))
            imageRefs.Add(texture, image = images.Add(texture));
        return image;
    }

    public string SectionHelpRef(string sectionKey)
    {
        return VoicePacksPageModel.SectionHelpRefOf(sectionKey);
    }

    // Fallback shares the footer's Keyed entry so a missing instance never leaks a raw English token
    // into a translated page. SaveStatus stays a raw token: the footer maps status tokens itself and
    // must keep matching on them.
    public string BuildIdentity => SqueakerMod.Instance != null ? SqueakerMod.BuildIdentity() : "US.Footer.Build.Unknown".Translate();

    public string SaveStatus => SqueakerMod.Instance?.SaveState.ToString() ?? "Unknown";

    public bool SaveStatusVisible => SqueakerMod.Instance?.SaveStatusVisible ?? true;

    public bool IsDirty => SqueakerMod.Instance?.IsSettingsDirty ?? false;
    public string ResponseExplanation
    {
        get
        {
            var row = BuildView().ActionScopes.FirstOrDefault(x => x.ActionKey == state.TuningSelectedAction);
            if (row.ActionKey != null) return row.Explanation;
            var configuration = settings.CaptureBehaviorConfiguration();
            return string.Format(System.Globalization.CultureInfo.CurrentCulture, "US.Response.Profile".Translate().ToString(),
                configuration.SystemVolume, configuration.Activity, configuration.SourceMode,
                ("US.Kernel." + SqueakerRuntime.PolicyStatus).Translate());
        }
    }

    public void SetMode(SqueakVoicePackMode mode)
    {
        settings.CommitVoicePackMode(mode);
    }

    public float EffectiveGlobalVolume => settings.globalVolumeFactor;

    public void SetGlobalVolume(float value)
    {
        if (!uiCostActive) { settings.SetGlobalVolume(value); return; }
        long started = Stopwatch.GetTimestamp();
        float before = settings.globalVolumeFactor;
        uiVolumeRequests++;
        uiLastVolumeMs = (started - uiCostStarted) * 1000.0 / Stopwatch.Frequency;
        try { settings.SetGlobalVolume(value); }
        finally
        {
            if (!before.Equals(settings.globalVolumeFactor)) uiVolumeChanges++;
            long ticks = Stopwatch.GetTimestamp() - started;
            uiVolumeTicks += ticks; uiVolumeMaxTicks = Math.Max(uiVolumeMaxTicks, ticks);
        }
    }

    public double Activity => settings.activity;
    public void SetActivity(double value) => settings.SetActivity(value);

    public void SetDistancePreset(SqueakDistancePreset preset)
    {
        settings.SetDistancePreset(preset);
    }

    public void SetDistanceRange(float start, float end)
    {
        settings.SetDistanceRange(start, end);
    }



    public void SetTalkingScaling(bool value) => settings.SetTalkingScaling(value);

    public void SetCameraIndicator(bool value)
    {
        settings.SetCameraIndicator(value);
    }

    public void SetEasterEggs(bool value)
    {
        settings.SetAllowEasterEggSounds(value);
    }

    public void SetEatParameter(string key, string value)
    {
        if (!CanResetTuningArea()) return;
        Type type = key == "phase" ? typeof(EatPhase) : key == "nutritionScope" ? typeof(EatNutritionScope) : typeof(EatDrugScope);
        int? parsed = value == "" ? null : Convert.ToInt32(Enum.Parse(type, value));
        settings.SetEatParameter(key, parsed, state.TuningLayer == 0 ? "" : state.TuningRaceDefName,
            state.TuningLayer == 2 ? state.TuningXenotypeDefName : "");
        cachedView = null;
    }


    public void SetSelectParameter(string key, string value)
    {
        if (!CanResetTuningArea()) return; // An incomplete Race/Xeno selection never falls back to the Pawn profile.
        settings.SetSelectParameter(key, value == "" ? null : bool.Parse(value),
            state.TuningLayer == 0 ? "" : state.TuningRaceDefName,
            state.TuningLayer == 2 ? state.TuningXenotypeDefName : "");
        cachedView = null;
    }



    public void SetDevLoggingMode(SqueakDevLoggingMode mode)
    {
        settings.SetDevLoggingMode(mode);
        UsTextFitAudit.SynchronizeWindowPolicies();
    }

    // === Developer layout diagnosis (R3-B) =====================================================
    // Per-window, never persisted, and NOT routed through GameSettings: these are developer
    // switches over this window's own diagnostic scope. The geometry instrument is per HOST, so enabling it
    // here cannot reach the diagnostics panel's host or any other window's.
    private UiHost? host;

    /// <summary>
    /// A report was asked for and has not been produced yet. The window consumes this after a real draw pass
    /// (see <see cref="ConsumeLayoutReportRequest"/>), which is what makes the report one-shot: the request is
    /// cleared in the same call that produces it, so the next pass reports nothing new.
    /// </summary>
    private bool layoutReportPending;
    private int requestedAfterReportPass = -1;

    /// <summary>
    /// What this window's Report control is currently saying (RPT1.1). It is written ONLY where one of the
    /// audit's own facts is known - a refused request, an accepted wait, or a produced pass - so a success
    /// sentence can never be built out of a click.
    /// </summary>
    private LayoutReportOutcome reportOutcome = LayoutReportOutcome.None;

    /// <summary>
    /// The pass the last PRODUCED report described, or -1. Naming it in the sentence is what makes a later
    /// re-click's newest result distinguishable from the previous one (RPT1.1).
    /// </summary>
    private int lastReportPass = -1;

    /// <summary>
    /// What the Report control says. <see cref="None"/> means "the instrument has not been asked anything
    /// since it last changed", and the sentence is then derived from the instrument's own state - so the line
    /// can never keep claiming a reason that the developer has just changed (RPT1.2's "real reason").
    /// </summary>
    private enum LayoutReportOutcome
    {
        None,
        Ready,
        CaptureOff,
        RefusedCaptureOff,
        Unavailable,
        NoScope,
        Waiting,
        Written,
        NotProduced,
    }

    /// <summary>
    /// The host this window's page is drawn by. The developer switches are per-host, and this is how a page
    /// command reaches the instrument of ITS OWN host rather than a process-wide flag. The production host
    /// factory attaches it (next to the revision source); a harness fake attaches its own.
    /// </summary>
    public void AttachHost(UiHost host)
    {
#if US_RW17
        state.FallbackMemo?.Retire();
        state.FallbackMemo = new FallbackProjectionMemo();
        cachedView = null;
#endif
        this.host = host;
        observedPolicy = SqueakerRuntime.CurrentPolicy;
        // Also pairs the legal direct Host factory path, where no WindowStack raises HostDetached.
        host.CreateContext(1).State("us/settings-source-borrow", () => this, value => value.DetachHost(host));
    }

    // Paired with the window's Host lifetime, not with the business settings lifetime.
    internal void DetachHost(UiHost released)
    {
        if (!ReferenceEquals(host, released)) return;
#if US_RW17
        state.FallbackMemo?.Retire();
        state.FallbackMemo = null;
#endif
        behaviorDisplayAttachment?.Dispose();
        behaviorDisplayAttachment = null;
        displayRows = Array.Empty<ActionTuningRecord>();
        displayDefinitions = displayPolicy = displayCatalog = displayRoster = displayDirectory = null;
        displayConfiguration = null;
        displayPublishedAction = null;
        displayActionRevisions.Clear();
        host = null;
        revisionSource = null;
        uiCostActive = false;
        uiCostTrace = SqueakLog.LayoutTrace;
        cachedView = null;
        cachedRevision = -1;
        effectiveFields.Clear();
        effectiveFieldsView = null;
        imageRefs.Clear();
        layoutReportPending = false;
        requestedAfterReportPass = -1;
        reportOutcome = LayoutReportOutcome.None;
    }

    // A process-only Dev choice is not a settings edit. Refresh the existing view/layout clocks
    // together, without publishing another configuration or discarding this window's context.
    internal void SynchronizeRuntimePolicy()
    {
        var policy = SqueakerRuntime.CurrentPolicy;
        if (ReferenceEquals(observedPolicy, policy)) return;
        observedPolicy = policy;
        host?.Invalidate();
    }

    /// <summary>The switch's own checked state: what the instrument actually honoured, never the request.</summary>
    public bool LayoutCaptureOn => UsTextFitAudit.GetDevGeometryStatus(host)
        is UsTextFitAudit.DevGeometryStatus.Active or UsTextFitAudit.DevGeometryStatus.Overlay;

    /// <summary>Actual independent outline state, including changes made by the companion panel.</summary>
    public bool LayoutOutlineOn => UsTextFitAudit.GetDevGeometryStatus(host)
        is UsTextFitAudit.DevGeometryStatus.OutlineOnly or UsTextFitAudit.DevGeometryStatus.Overlay;

    /// <summary>
    /// The status sentence for the developer. The "unavailable" state is derived from the CARRIER, not from a
    /// failed click: a development build on a release payload reports that the tool is missing, which is the
    /// difference between "nothing was captured" and "capture cannot run here".
    /// </summary>
    public string LayoutDiagnosisStatus
    {
        get
        {
            if (host == null) return "US.Diagnostics.Geometry.NoScope".Translate();
            switch (UsTextFitAudit.GetDevGeometryStatus(host))
            {
                case UsTextFitAudit.DevGeometryStatus.Unavailable:
                    return "US.Diagnostics.Geometry.Unavailable".Translate();
                case UsTextFitAudit.DevGeometryStatus.Overlay:
                    return "US.Diagnostics.Geometry.Overlay".Translate();
                case UsTextFitAudit.DevGeometryStatus.OutlineOnly:
                    return "US.Diagnostics.Geometry.OutlineOnly".Translate();
                case UsTextFitAudit.DevGeometryStatus.Active:
                    return "US.Diagnostics.Geometry.Active".Translate();
                case UsTextFitAudit.DevGeometryStatus.ScopeMissing:
                    return "US.Diagnostics.Geometry.NoScope".Translate();
                default:
                    return "US.Diagnostics.Geometry.Off".Translate();
            }
        }
    }

    /// <summary>
    /// The outcome of this window's Report control, as the sentence the page prints immediately below the
    /// Report button (RPT1.1). READ-ONLY for the page: the button's own command is the only writer, and every
    /// sentence is a Keyed entry, so the same translation mechanism carries it.
    /// <para>
    /// Success is tied to the pass the audit actually generated (<see cref="lastReportPass"/>), never to the
    /// click: <see cref="RequestLayoutReport"/> leaves the line at "requested", and only
    /// <see cref="ConsumeLayoutReportRequest"/> returning a pass turns it into "written". When capture is off
    /// or the carrier has no instrument, the same line names THAT reason instead of a generic failure
    /// (RPT1.2).
    /// </para>
    /// </summary>
    public string LayoutReportStatus
    {
        get
        {
            LayoutReportOutcome current = IdleReportOutcome(host);
            LayoutReportOutcome outcome = reportOutcome;
            if (outcome == LayoutReportOutcome.None || outcome == LayoutReportOutcome.Ready
                || outcome == LayoutReportOutcome.CaptureOff || outcome == LayoutReportOutcome.Unavailable
                || outcome == LayoutReportOutcome.NoScope)
            {
                outcome = current;
            }
            else if (outcome == LayoutReportOutcome.RefusedCaptureOff && current != LayoutReportOutcome.CaptureOff)
            {
                outcome = current;
            }
            switch (outcome)
            {
                case LayoutReportOutcome.Written:
                    return WrittenReportSentence(lastReportPass);
                case LayoutReportOutcome.Waiting:
                    return "US.Diagnostics.Geometry.Report.Waiting".Translate();
                case LayoutReportOutcome.NotProduced:
                    return "US.Diagnostics.Geometry.Report.NotProduced".Translate();
                case LayoutReportOutcome.RefusedCaptureOff:
                    return "US.Diagnostics.Geometry.Report.RefusedCaptureOff".Translate();
                case LayoutReportOutcome.Unavailable:
                    return "US.Diagnostics.Geometry.Report.Unavailable".Translate();
                case LayoutReportOutcome.NoScope:
                    return "US.Diagnostics.Geometry.Report.NoScope".Translate();
                case LayoutReportOutcome.Ready:
                    return "US.Diagnostics.Geometry.Report.Ready".Translate();
                default:
                    return "US.Diagnostics.Geometry.Report.CaptureOff".Translate();
            }
        }
    }

    /// <summary>
    /// The sentence for the state the instrument is in when no attempt is recorded. This is the "real reason"
    /// half of RPT1.2: it is read from the carrier's own status, so a shipped build says the tool is missing
    /// and a window without a scope says exactly that, rather than blaming a capture that never ran.
    /// </summary>
    private static LayoutReportOutcome IdleReportOutcome(UiHost? host)
    {
        switch (UsTextFitAudit.GetDevGeometryStatus(host))
        {
            case UsTextFitAudit.DevGeometryStatus.Unavailable:
                return LayoutReportOutcome.Unavailable;
            case UsTextFitAudit.DevGeometryStatus.ScopeMissing:
                return LayoutReportOutcome.NoScope;
            case UsTextFitAudit.DevGeometryStatus.Active:
            case UsTextFitAudit.DevGeometryStatus.Overlay:
                return LayoutReportOutcome.Ready;
            default:
                return LayoutReportOutcome.CaptureOff;
        }
    }

    /// <summary>The success sentence, carrying the pass the report was generated from as its format argument.</summary>
    private static string WrittenReportSentence(int pass)
    {
        string template = "US.Diagnostics.Geometry.Report.Written".Translate();
        return string.Format(System.Globalization.CultureInfo.InvariantCulture, template, pass);
    }

    public void SetLayoutCapture(bool on)
    {
        UsTextFitAudit.SetGeometryCapture(host, on);
        // Readback comes from the one audit owner, not a second copy of the two switch states.
        // The instrument moved, so a sentence that described the OLD instrument state ("capture is off") must
        // not stay up: drop back to "nothing asked yet" and let the sentence follow the instrument (RPT1.2).
        if (reportOutcome != LayoutReportOutcome.Waiting
            && reportOutcome != LayoutReportOutcome.Written
            && reportOutcome != LayoutReportOutcome.NotProduced)
        {
            reportOutcome = LayoutReportOutcome.None;
        }
    }

    public void SetLayoutOutline(bool on)
    {
        UsTextFitAudit.SetGeometryOverlay(host, on);
    }

    public void OpenDeveloperPanel() => UniversalSqueaker.UI.Dev.UsDevPanelWindow.OpenOrFocus();
    internal void OpenResponseDiagnostics() => SqueakDebug.OpenDiagnostics();
    internal bool CanOpenResponseDiagnostics => Find.CurrentMap != null;
    internal string ResponseDiagnosticsEntryStatus => (CanOpenResponseDiagnostics ? "US.Diagnostics.Capture.EntryHint" : "US.Diagnostics.Capture.NoMap").Translate();

    public void RequestLayoutReport()
    {
        // A request that cannot be honoured is NOT left pending: the audit refuses it at request time, so
        // nothing here can be satisfied by a later enable (R3-B fix 7).
        layoutReportPending = UsTextFitAudit.RequestGeometryReport(host);
        if (layoutReportPending)
        {
            requestedAfterReportPass = UsTextFitAudit.FindOpenScope(host)?.LastGeometryReportPass ?? -1;
            // Accepted: the line now says what happens next, not that it already succeeded (RPT1.1).
            reportOutcome = LayoutReportOutcome.Waiting;
            return;
        }

        // Refused: the line says the REAL reason (RPT1.2). "No report written because capture is off" is a
        // different sentence from the idle "capture is off", so a click that cannot produce a report still
        // changes what the developer reads - a click with no visible answer at all was the reported defect.
        LayoutReportOutcome reason = IdleReportOutcome(host);
        reportOutcome = reason == LayoutReportOutcome.CaptureOff
            ? LayoutReportOutcome.RefusedCaptureOff
            : reason;
    }

    /// <summary>
    /// Produces the pending report if a pass has completed since it was requested, clearing the request in the
    /// same step. A return of -1 means "nothing was written" - no request, or the pass it waits on has not
    /// completed - so the request survives to the next pass. One request is one report.
    /// </summary>
    public int ConsumeLayoutReportRequest()
    {
        if (!layoutReportPending || host == null) return -1;

        int pass = UsTextFitAudit.PublishGeometryReport(host);
        var scope = UsTextFitAudit.FindOpenScope(host);
        // The window's audit may already have published during this BeforeDraw. Adopt that
        // actual newer receipt, never an old report merely because one exists (RPT1 D1).
        if (pass < 0 && scope != null && scope.LastGeometryReportPass > requestedAfterReportPass)
            pass = scope.LastGeometryReportPass;
        if (pass >= 0)
        {
            layoutReportPending = false;
            // The pass IS the result the line prints, so a re-click can be told from the previous report by
            // the number alone (RPT1.1).
            lastReportPass = pass;
            reportOutcome = LayoutReportOutcome.Written;
            return pass;
        }

        // No report yet. Retire the request ONLY when it can no longer be honoured - the capture is off or
        // the carrier has no instrument - so a Dev/OFF request still cannot dangle into a later enable.
        // Retiring merely because an EARLIER report exists was the D1 defect: after the first report the
        // request was cleared on its first consume attempt, which runs right after the click and before the
        // next pass, so every later request in the same window died instead of waiting for its pass.
        UsTextFitAudit.DevGeometryStatus status = UsTextFitAudit.GetDevGeometryStatus(host);
        if (status != UsTextFitAudit.DevGeometryStatus.Active
            && status != UsTextFitAudit.DevGeometryStatus.Overlay)
        {
            layoutReportPending = false;
            // The reason the report can no longer be produced, from the instrument itself (RPT1.2).
            reportOutcome = IdleReportOutcome(host);
            return -1;
        }

        // Still instrumented, yet the audit no longer holds the request: it retired it without a report (the
        // completed pass carried no capture). Say THAT, rather than leaving "requested" up for ever.
        if (UsTextFitAudit.FindOpenScope(host)?.IsGeometryReportPending != true)
        {
            layoutReportPending = false;
            reportOutcome = LayoutReportOutcome.NotProduced;
        }

        return -1;
    }

    /// <summary>
    /// The structured rendering of the last explicit geometry report, from the SAME capture as the text the
    /// developer log carries (R3-B fix 5 / B1's "two renderings, one capture"). Null until a report exists.
    /// <para>
    /// internal, and here rather than on the audit, for the API-tier reason the audit's own accessor records:
    /// the carrier's snapshot type is public there but unlisted in its <c>docs/api-tiers.md</c>, so a US
    /// surface that names it must not be public. The harness reads it from this assembly against the real
    /// bound commands, which is where the same-pass claim is asserted.
    /// </para>
    /// </summary>
    internal UiDevGeometrySnapshot? LayoutReportSnapshot =>
        host != null ? UsTextFitAudit.FindOpenScope(host)?.LatestGeometryReport : null;

    public void SetLocalizeDebugActions(bool value)
    {
        settings.SetLocalizeDebugActions(value);
    }

    public void SetActiveTab(string tab)
    {
        VoicePacksPageModel.SetActiveTab(state, tab);
    }

    public void ScrollToSection(string sectionKey)
    {
        VoicePacksPageModel.ScrollToSection(state, sectionKey);
    }

    public void SetHelpPanelOpen(bool open)
    {
        state.HelpPanelOpen = open;
    }
    // US-ESC1 tree cancel layers. Can reads the SAME projection the card shows, so "is there a selection
    // to return from" has one answer; Cancel is state-only - it never touches settings, persistence or
    // routing, and it never clears filters (§4.1).
    public bool CanCancelDomainSelection()
        => VoicePacksPageModel.CanCancelDomainSelection(state, BuildView());
    public void CancelDomainSelection()
        => VoicePacksPageModel.CancelDomainSelection(state);
    public bool CanCancelTuningTarget()
        => VoicePacksPageModel.CanCancelTuningTarget(state, BuildView());
    public void CancelTuningTarget()
        => VoicePacksPageModel.CancelTuningTarget(state, BuildView());

    public void SetTuningLayer(int layer)
    {
        VoicePacksPageModel.SetTuningLayer(state, layer);
    }

    public void SetTuningDomain(string raceDefName, string targetDefName)
    {
        VoicePacksPageModel.SetTuningDomain(state, raceDefName, targetDefName);
    }

    public void SelectDomain(SqueakVoicePackScope scope, string raceDefName, string targetDefName)
    {
        VoicePacksPageModel.SelectDomain(state, scope, raceDefName, targetDefName);
    }

    public void SetDomainFilter(SqueakDomainFilterKind kind, bool flag)
    {
        VoicePacksPageModel.SetDomainFilter(state, kind, flag);
    }

    public void SetPackFilter(string author)
    {
        VoicePacksPageModel.SetPackFilter(state, author);
    }

    public void SetRaceFilter(string raceDefName)
    {
        VoicePacksPageModel.SetRaceFilter(settings, state, raceDefName);
    }

    public void SetXenotypeFilter(string xenotypeDefName)
    {
        VoicePacksPageModel.SetXenotypeFilter(state, xenotypeDefName);
    }

    public void SetSearchText(string text)
    {
        VoicePacksPageModel.SetSearchText(state, text);
    }

    // US-PACK1: the two domain lists' own searches retired WITH the browse cards; the unified keyword
    // above is the page's only text condition. The card gesture and the result-layer return take their place.
    public void TogglePackCard(string packKey)
    {
        VoicePacksPageModel.TogglePackCard(state, packKey);
    }

    public bool CanCancelPackResults()
        => VoicePacksPageModel.CanCancelPackResults(state, BuildView());

    public void CancelPackResults()
        => VoicePacksPageModel.CancelPackResults(state, BuildView());
    // ---------------------------------------------------------------------------------------------
    // US-RESET1 (UI integration, review1-scoped): the restore facades. Each method calls the backend
    // restore exactly once; the backend's own publish/persistence funnel is never re-called here, and
    // the returned outcome is the only save claim the UI may make. The area/row identity is the page's
    // EXACT tuning layer - an empty or invalid target is Rejected, never a silent fall back to Global.
    // NO draft handling lives here: a direct caller (the PM boundary probe, the backend harness) must
    // not disturb an unrelated open edit; the host command ends an edit only after Applied and only
    // for the fields the restore wrote (EndAffectedEdit below).
    // ---------------------------------------------------------------------------------------------

    /// <summary>Layer-identity validity for the area/row restores: layer 0 is the (legitimately empty)
    /// Global domain; layer 1 needs the race; layer 2 needs race AND xenotype (the XG1 empty target
    /// must not restore as Global).</summary>
    public bool CanResetTuningArea() => state.TuningLayer switch
    {
        0 => true,
        1 => state.TuningRaceDefName.Length > 0,
        2 => state.TuningRaceDefName.Length > 0 && state.TuningXenotypeDefName.Length > 0,
        _ => false,
    };

    public SqueakResetOutcome ResetAllSettings() => settings.ResetAllSettings();

    public SqueakResetOutcome ResetDistanceDefaults() => settings.ResetDistanceDefaults();

    public SqueakResetOutcome ResetNormalArea(SqueakNormalResetArea area) => settings.ResetNormalArea(area);

    public SqueakResetOutcome ResetActionTuningRow(string actionKey)
    {
        if (!CanResetTuningArea()) return SqueakResetOutcome.Rejected;
        VoicePacksPageModel.GetTuningWriteDomain(state, out string race, out string child);
        var result = settings.ResetActionTuningRow(actionKey, race, child);
        SetRowResult(actionKey, race, child, "US.B.Restore." + result);
        if (result == SqueakResetOutcome.Applied) NoteActionPublication(actionKey);
        return result;
    }

    public SqueakResetOutcome ResetActionTuningArea()
    {
        if (!CanResetTuningArea()) return SqueakResetOutcome.Rejected;
        VoicePacksPageModel.GetTuningWriteDomain(state, out string race, out string child);
        return settings.ResetActionTuningArea(race, child);
    }



    /// <summary>US-RESET1 review1: the mechanism half of the scoped draft end - the DECISION (which
    /// element this operation affects, and whether the outcome was Applied) stays with the host
    /// command that knows the target; this only walks ONE rung of the ladder on the attached host.</summary>
    public void EndAffectedEdit(Func<string, bool> editIsAffected)
        => UsKernelSettingsHost.EndAffectedEdit(host, editIsAffected);

    // VF1定稿 A2/A4: the multiplier facade rides the same state identity as the scope facade.


    public void ResetActionToPreset(string actionKey)
    {
        VoicePacksPageModel.ResetActionTuningToPreset(settings, state, actionKey);
    }

    internal bool TryResetActionToPreset(string actionKey, out IReadOnlyCollection<string> affectedFields)
        => VoicePacksPageModel.TryResetActionTuningToPreset(settings, state, actionKey, out affectedFields);

    bool IUsBehaviorFieldSource.TryResetActionToPreset(string action, out IReadOnlyCollection<string> affectedFields)
        => TryResetActionToPreset(action, out affectedFields);
    string IUsBehaviorFieldSource.ReadActionField(string field, string action, string race, string child)
        => ReadActionFieldForView(field, action, race, child);
    string IUsBehaviorFieldSource.EffectiveFieldSummary(string field, string action, string race, string child, IUiTranslation translation)
        => EffectiveFieldSummary(field, action, race, child, translation);
    string IUsBehaviorFieldSource.SourceStatusSummary(IUiTranslation translation) => SourceStatusSummary(translation);

    // VF1定稿: the area/selection commands are page-state writes; the table commands go through the
    // model facade onto the store (the single authority for per-race final tables).
    public void SetTuningArea(int area) => VoicePacksPageModel.SetTuningArea(state, area);
    public void SetTuningSelectedAction(string actionKey) => VoicePacksPageModel.SetTuningSelectedAction(state, actionKey);
    void IUsBehaviorActionExpansion.SetActionExpansion(string action, Action invalidate) => SetActionExpansion(action, invalidate);
    internal void SetActionExpansion(string actionKey, Action invalidate)
    {
        if (uiCostActive)
        {
            uiExpansions++;
            uiLastExpansionMs = (Stopwatch.GetTimestamp() - uiCostStarted) * 1000.0 / Stopwatch.Frequency;
        }
        // This command changes only the selected drawer in page state. Its visibility still needs
        // an arrangement, but the full catalog/action projection has no selected-drawer input.
        // Preserve only an already-current view across this one owned invalidation. Every ordinary
        // setter/direct bump and configuration/definition/policy change keeps BuildView's old checks.
        int before = revisionSource?.Invoke() ?? -1;
        var prior = cachedView;
        bool current = revisionSource != null && prior != null && cachedRevision == before;
        SetTuningSelectedAction(actionKey);
        invalidate();
        if (current && ReferenceEquals(prior, cachedView) && revisionSource?.Invoke() == unchecked(before + 1))
            cachedRevision = unchecked(before + 1);
    }
    public void SetFallbackSelection(string? race, string? entryAction) => VoicePacksPageModel.SetFallbackSelection(state, race, entryAction);
    public void SetFallbackQueries(string? soundQuery, string? newRaceQuery) => VoicePacksPageModel.SetFallbackQueries(state, soundQuery, newRaceQuery);
    public void SetFallbackEntry(string actionKey, string? soundDefName) => VoicePacksPageModel.SetFallbackEntry(settings, state, actionKey, soundDefName);
    public void CreateFallbackTable(string raceDefName) => VoicePacksPageModel.CreateFallbackTable(settings, state, raceDefName);
    public void RestoreFallbackDefault() => VoicePacksPageModel.RestoreFallbackDefault(settings, state);
    public void DeleteFallbackTable(string raceDefName) => VoicePacksPageModel.DeleteFallbackTable(settings, state, raceDefName);

    public void SetActionScope(string actionKey, BehaviorScope? scope)
    {
        VoicePacksPageModel.SetActionScope(settings, state, actionKey, scope);
        // The actual configuration identity and exact other inputs are checked at capture.
        NoteActionPublication(actionKey);
    }





    public void ToggleBaselinePreset(string presetDefName)
    {
        VoicePacksPageModel.ToggleBaselinePresetSelection(state, presetDefName);
    }

    public void ToggleBaselineRace(string presetDefName, string raceDefName, bool selected)
    {
        VoicePacksPageModel.ToggleBaselineRaceSelection(state, presetDefName, raceDefName, selected);
    }

    public void ToggleBaselineXenotype(string presetDefName, string raceDefName, string xenotypeDefName, bool selected)
    {
        VoicePacksPageModel.ToggleBaselineXenotypeSelection(state, presetDefName, raceDefName, xenotypeDefName, selected);
    }

    public void ImportBaselinePreset(string presetDefName)
    {
        VoicePacksPageModel.ImportBaselinePresetSelection(settings, presetDefName, state);
    }

    public void ToggleVoicePack(SqueakVoicePackScope scope, string raceDefName, string targetDefName, string packKey, bool enabled)
    {
        VoicePacksPageModel.ToggleVoicePack(settings, scope, raceDefName, targetDefName, packKey, enabled);
    }

    public void ForgetUnavailable(SqueakVoicePackScope scope, string raceDefName, string targetDefName)
    {
        VoicePacksPageModel.ForgetUnavailable(settings, scope, raceDefName, targetDefName);
    }

    // UIR-002/003 (WO-US-UI-REFACTOR-20261014 + CORRECTIONS-R1 topic 3): the board exits and the
    // teaching toggle. The intro is a PERSISTED UI preference (unlike the help panel, which stays
    // per-window): the setter writes the setting through the standard save funnel - which queues
    // persistence only; no audio-runtime notification exists on this field anywhere - and mirrors
    // the page state so the same-pass drawing follows immediately.
    public void SetIntroOpen(bool open)
    {
        state.IntroOpen = open;
        settings.SetUiIntroCollapsed(!open);
    }

    public void ToggleIntro()
    {
        SetIntroOpen(!state.IntroOpen);
    }

    /// <summary>
    /// UIR-003 / CORRECTIONS-R1 topic 2: the card's atomic navigation intent. The row (plain facts
    /// already projected for this pass) is looked up read-only; the model applies the derived intent
    /// and returns the destination to arm - an FL-materialized "pack-card-row#<key>" identity, the
    /// static "packs-fallback" section, or "". Writes NO settings: no selection, no mode, nothing
    /// persisted.
    /// </summary>
    public string OpenRaceTarget(string raceDefName)
    {
        IReadOnlyList<RaceBoardRow> rows = BuildView().RaceBoard.Rows;
        for (int i = 0; i < rows.Count; i++)
        {
            if (string.Equals(rows[i].RaceDefName, raceDefName, StringComparison.Ordinal))
            {
                return VoicePacksPageModel.ApplyOpenRaceTarget(state, rows[i]);
            }
        }

        return "";
    }

    /// <summary>The board's explicit single-target enable (UIR-003): the SAME per-domain
    /// whole-selection write chain the Packs row switch uses; never the mode.</summary>
    /// <summary>OVT-003: the xenotype directory row's open exit (see the model method): exact
    /// target identity, no race claim without a real declaration, zero persisted writes.</summary>
    public string OpenXenotypeTarget(string targetDefName)
    {
        IReadOnlyList<XenotypeBoardRow> rows = BuildView().RaceBoard.Xenotypes;
        for (int i = 0; i < rows.Count; i++)
        {
            if (string.Equals(rows[i].DefName, targetDefName, StringComparison.Ordinal))
            {
                return VoicePacksPageModel.ApplyOpenXenotypeTarget(state, rows[i]);
            }
        }

        return "";
    }

    public void QuickEnableRacePack(SqueakVoicePackScope scope, string raceDefName, string targetDefName, string packKey)
    {
        VoicePacksPageModel.QuickEnableRacePack(settings, scope, raceDefName, targetDefName, packKey);
    }

    // UIR-006: the active swatch. The settings layer owns persistence (SetUiSwatchId -> the page's
    // standard QueuePersistence funnel); this facade adds the ONE colour-only live invalidation: the
    // attached host's own theme bag is re-tinted in place through the carrier resolver, which advances
    // ColourRevision (dropping the cached region clones) and leaves LayoutRevision, the session, the
    // scroll positions and the focus untouched. No host rebuild, no second swatch state. The window
    // chrome's own bag follows on the window's next pass (its poll).
    public string UiSwatchId => settings != null && UsSwatches.IsKnown(settings.uiSwatchId)
        ? settings.uiSwatchId
        : UsSwatches.DefaultId;

    public void SetUiSwatch(string swatchId)
    {
        // UIR-006: ONE seam for the live switch - the page host's own bag and the shared chrome bag
        // are repainted inside UsKernelSettingsHost.ApplySwatchLive (colour clock only; persistence
        // stays in the settings funnel this call goes through, and a same-value press stays silent).
        UsKernelSettingsHost.ApplySwatchLive(settings, host, UsTheme.ChromeTheme, swatchId);
    }
}
