using System;
using UnityEngine;
using Verse;

namespace UniversalSqueaker;

internal sealed class SettingsWindow : Window
{
    private readonly SettingsWindowOwner owner;
    private readonly NativeSettingsPage page;
    private SettingsClose intent;
    private bool released;
    private string? notice;
    private bool awaitingPublication;

    internal SettingsWindow(SettingsWindowOwner owner, string? noticeKey)
    {
        this.owner = owner;
        page = new NativeSettingsPage(owner);
        if (noticeKey != null) notice = noticeKey.Translate();
        layer = WindowLayer.Dialog;
        doCloseX = true;
        forcePause = true;
        preventCameraMotion = true;
        absorbInputAroundWindow = true;
        closeOnCancel = true;
        draggable = true;
    }

    public override Vector2 InitialSize => new(Math.Min(Verse.UI.screenWidth - 16f, 860f),
        Math.Min(Verse.UI.screenHeight - 16f, 668f));

    public override void OnCancelKeyPressed()
    {
        if (!owner.Owns(this)) return;
        if (page.CancelConfirmation()) Event.current.Use();
        else if (owner.Numbers.Draft != null)
        {
            if (owner.Numbers.CanCancelOnEscape) CancelField();
            Event.current.Use();
        }
        else if (page.Back()) Event.current.Use();
        else base.OnCancelKeyPressed();
    }

    private void CancelField()
    {
        owner.Numbers.Cancel();
        GUI.FocusControl(null);
    }

    private void ApplyField()
    {
        if (owner.ResolveDraft(explicitApply: true)) GUI.FocusControl(null);
    }

    public override void OnAcceptKeyPressed()
    {
        if (!owner.Owns(this) || !string.IsNullOrEmpty(Input.compositionString)) return;
        if (owner.Numbers.Draft == null) { base.OnAcceptKeyPressed(); return; }
        if (!owner.Numbers.Draft.RequiresDecision) ApplyField();
        Event.current.Use();
    }

    public override bool OnCloseRequest()
    {
        if (!owner.Owns(this)) return true;
        var request = intent;
        intent = SettingsClose.Save;
        if (!released) released = owner.TryClose(request);
        return released;
    }

    public override void PostClose()
    {
        try { base.PostClose(); }
        finally { owner.Closed(this); }
    }

    public override void DoWindowContents(Rect inRect)
    {
        if (released || !owner.Owns(this)) return;
        using var style = TextBlock.Default();
        var session = owner.Session;
        var state = session?.Read();
        if (awaitingPublication && state is { PublicationPending: false })
        {
            awaitingPublication = false;
            notice = null;
        }
        page.Heading(new Rect(0f, 0f, inRect.width * .46f, 40f), state?.Output.Status ?? default);
        if (session == null || state == null)
        {
            Widgets.Label(new Rect(0f, 52f, inRect.width, 90f), owner.FailureMessage);
            if (!owner.RestartRequired && owner.Failure.Length != 0 &&
                Widgets.ButtonText(new Rect(0f, 148f, 180f, 36f), "US.Basic.Retry".Translate()))
                owner.RetryInitialization();
            DrawFooter(inRect, null);
            return;
        }

        if (owner.Numbers.Draft is { RequiresDecision: true } draft)
        {
            Recover(inRect, draft);
            return;
        }
        float header = 52f;
        if (!state.Readable)
        {
            Widgets.Label(new Rect(0f, header, inRect.width, 42f), "US.Basic.ReadOnly".Translate());
            header += 46f;
        }
        var closeFailure = owner.ReadCloseFailure();
        float footer = closeFailure == null ? 54f : 154f;
        var body = new Rect(0f, header, inRect.width, Math.Max(1f, inRect.height - header - footer));
        var mixer = new Rect(inRect.width * .46f, 0f, inRect.width * .54f - 32f, 40f);
        var edit = page.Draw(body, mixer, state, session);
        if (edit != null && state.Readable && owner.ResolveDraft())
        {
            var result = session.Execute(edit);
            state = session.Read();
            if (edit is RemoveMissingPack removed && result.Outcome == SettingsOutcome.Queued)
                page.Removed(removed, state);
            awaitingPublication = result.Outcome == SettingsOutcome.CommittedPending;
            notice = result.Outcome switch
            {
                SettingsOutcome.Rejected when result.Detail == "ConfigDocumentChangedSinceLoad" =>
                    "US.Basic.ExternalChange".Translate().ToString(),
                SettingsOutcome.Rejected when result.Detail == "BehaviorSourceCandidateRejected" =>
                    "US.Native.SourceNotSaved".Translate().ToString(),
                SettingsOutcome.Rejected when result.Detail is "ProtectedOverrideContent"
                    or "ProtectedSelectionContent" or "ProtectedSettingsContent" =>
                    "US.Basic.ProtectedContent".Translate().ToString(),
                SettingsOutcome.Rejected => "US.Panel.Rejected".Translate() + " " + result.Detail,
                SettingsOutcome.CommittedPending => "US.Panel.CommittedPending".Translate() + " " + result.Detail,
                _ => result.Detail
            };
        }
        if (owner.Numbers.Draft is { } active)
        {
            var y = inRect.height - 40f;
            Widgets.LabelEllipses(new Rect(0f, y, inRect.width, 40f), active.Label + "  ·  " + "US.Native.FinishNumber".Translate());
            return;
        }
        DrawFooter(inRect, state, closeFailure);
    }

    // Transfers and interrupted windows can carry an advanced field that
    // the basic page doesn't list. Keep its exact command and original text.
    private void Recover(Rect rect, SettingsDraft draft)
    {
        string label = draft.Original switch
        {
            SetActivity => "US.Native.Frequency".Translate(),
            SetVolume => "US.Basic.Volume".Translate(),
            _ => draft.Label
        };
        string unit = draft.Original switch
        {
            SetVolume => "%",
            SetActivity or SetAction<double> { Field: SettingsField.Volume or SettingsField.Pitch } => "×",
            SetAction<double> { Field: SettingsField.InteractionIntervalSeconds } => "s",
            _ => ""
        };
        string reason = "US.Native.ReviewReason".Translate();
        string help = draft.Error.Length > 0 ? draft.Error : UI.NumberEditor.Help(draft.Original);
        float width = Math.Min(580f, rect.width - 96f);
        float reasonHeight = Text.CalcHeight(reason, width);
        float labelHeight = Text.CalcHeight(label, width);
        float helpHeight = Math.Max(50f, Text.CalcHeight(help, width));
        float height = 166f + reasonHeight + labelHeight + helpHeight;
        float x = rect.center.x - width / 2f;
        float y = Math.Max(78f, rect.center.y - height / 2f);
        Widgets.DrawMenuSection(new Rect(x - 24f, y - 24f, width + 48f, height + 48f));
        using (new TextBlock(GameFont.Medium, TextAnchor.MiddleLeft))
            Widgets.Label(new Rect(x, y, width, 36f), "US.Native.ReviewEdit".Translate());
        y += 44f;
        Widgets.Label(new Rect(x, y, width, reasonHeight), reason);
        y += reasonHeight + 22f;
        Widgets.Label(new Rect(x, y, width, labelHeight), label);
        y += labelHeight + 6f;
        var input = new Rect(x, y, Math.Min(262f, width - 32f), 36f);
        string text = Widgets.TextField(input, draft.Text);
        using (new TextBlock(TextAnchor.MiddleLeft))
            Widgets.Label(new Rect(input.xMax + 8f, y, 24f, 36f), unit);
        if (text != draft.Text) owner.Numbers.Write(text);
        y += 44f;
        using (new TextBlock(draft.Error.Length == 0 ? ColoredText.SubtleGrayColor : ColoredText.ThreatColor))
            Widgets.Label(new Rect(x, y, width, helpHeight), help);
        y += helpHeight + 12f;
        if (Widgets.ButtonText(new Rect(x, y, 186f, 38f), "US.Panel.Apply".Translate()))
            ApplyField();
        else if (Widgets.ButtonText(new Rect(x + width - 180f, y, 180f, 38f),
            "US.Panel.DiscardField".Translate(), drawBackground: false))
            CancelField();
    }

    private void DrawFooter(Rect rect, SettingsSnapshot? state, string? closeFailure = null)
    {
        float y = rect.height - 40f;
        if (closeFailure != null)
        {
            string failure = (state?.Save == SettingsSave.Failed ? "US.Native.SaveFailed" : "US.Basic.CloseFailed")
                .Translate() + ": " + closeFailure;
            using (new TextBlock(ColoredText.ThreatColor))
                Widgets.Label(new Rect(0f, y - 108f, rect.width, 46f), failure);
            Widgets.Label(new Rect(0f, y - 58f, rect.width, 54f), "US.Basic.DiscardWarning".Translate());
            if (Widgets.ButtonText(new Rect(rect.width - 210f, y, 210f, 36f), "US.Basic.Retry".Translate()))
            {
                intent = SettingsClose.Retry;
                Close();
            }
            else if (Widgets.ButtonText(new Rect(0f, y, 252f, 36f), "US.Basic.Discard".Translate(),
                drawBackground: false))
            {
                intent = SettingsClose.Discard;
                Close();
            }
            return;
        }

        if (state != null)
        {
            bool failed = state.Save == SettingsSave.Failed;
            string status = state.Save == SettingsSave.Idle ? "" : ("US.Footer.SaveStatus." + state.Save).Translate().ToString();
            if (state.PublicationPending) status += "  " + "US.Panel.Applying".Translate();
            string detail = failed ? state.Failure : notice ?? "";
            var label = new Rect(0f, y - 6f, rect.width - (failed ? 148f : 0f), 48f);
            string line = (status + "  " + detail).Trim();
            var ink = failed ? ColoredText.ThreatColor : Color.white;
            if (line.Length == 0 && state.Readable)
            {
                line = page.SaveHint;
                ink = ColoredText.SubtleGrayColor;
            }
            else if (state.Save == SettingsSave.Saved && !state.PublicationPending && detail.Length == 0)
                ink = ColoredText.ExpectationsColor;
            using (new TextBlock(TextAnchor.MiddleLeft, ink))
                Widgets.LabelEllipses(label, line);
            if (line.Length > 0) TooltipHandler.TipRegion(label, line);
            if (failed && state.Readable && Widgets.ButtonText(new Rect(rect.width - 140f, y, 140f, 36f), "US.UI.Retry".Translate()))
                owner.Session!.Execute(new RetrySave());
        }
    }
}
