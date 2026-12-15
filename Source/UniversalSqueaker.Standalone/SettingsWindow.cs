using System;
using UnityEngine;
using Verse;

namespace UniversalSqueaker;

internal sealed class SettingsWindow : Window
{
    private readonly SettingsWindowOwner owner;
    private readonly NativeSettingsPage page = new();
    private SettingsClose intent;
    private bool released;
    private string? notice;

    internal SettingsWindow(SettingsWindowOwner owner, bool recovered)
    {
        this.owner = owner;
        if (recovered) notice = "US.Panel.Recovered".Translate();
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
        if (page.Back()) Event.current.Use();
        else base.OnCancelKeyPressed();
    }

    public override bool OnCloseRequest()
    {
        var request = intent;
        intent = SettingsClose.Save;
        return released || (released = owner.TryClose(request));
    }

    public override void PostClose()
    {
        try { base.PostClose(); }
        finally { owner.Closed(this); }
    }

    public override void DoWindowContents(Rect inRect)
    {
        if (released) return;
        using var style = TextBlock.Default();
        page.Heading(new Rect(0f, 0f, inRect.width * .46f, 40f));
        var session = owner.Session;
        if (session == null)
        {
            Widgets.Label(new Rect(0f, 52f, inRect.width, 90f), "US.Basic.Unavailable".Translate() + ": " + DiscoveryRuntime.Failure);
            DrawFooter(inRect, null);
            return;
        }

        var state = session.Read();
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
        if (edit != null && state.Readable)
        {
            var result = session.Execute(edit);
            state = session.Read();
            if (edit is RemoveMissingPack removed && result.Outcome == SettingsOutcome.Queued)
                page.Removed(removed, state);
            notice = result.Outcome switch
            {
                SettingsOutcome.Rejected => "US.Panel.Rejected".Translate() + " " + result.Detail,
                SettingsOutcome.CommittedPending => "US.Panel.CommittedPending".Translate() + " " + result.Detail,
                _ => result.Detail
            };
        }
        DrawFooter(inRect, state, closeFailure);
    }

    private void DrawFooter(Rect rect, SettingsSnapshot? state, string? closeFailure = null)
    {
        float y = rect.height - 40f;
        if (closeFailure != null)
        {
            string failure = "US.Basic.CloseFailed".Translate() + ": " + closeFailure;
            using (new TextBlock(ColoredText.ThreatColor))
                Widgets.Label(new Rect(0f, y - 108f, rect.width, 46f), failure);
            Widgets.Label(new Rect(0f, y - 58f, rect.width, 54f), "US.Basic.DiscardWarning".Translate());
            if (Widgets.ButtonText(new Rect(0f, y, 145f, 36f), "US.Basic.Retry".Translate()))
            {
                intent = SettingsClose.Retry;
                Close();
            }
            else if (Widgets.ButtonText(new Rect(155f, y, rect.width - 155f, 36f), "US.Basic.Discard".Translate()))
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
            var label = new Rect(0f, y - 6f, rect.width - (failed ? 285f : 145f), 48f);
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
            if (failed && state.Readable && Widgets.ButtonText(new Rect(rect.width - 280f, y, 132f, 36f), "US.UI.Retry".Translate()))
                owner.Session!.Execute(new RetrySave());
        }
        if (Widgets.ButtonText(new Rect(rect.width - 140f, y, 140f, 36f), "US.Basic.Close".Translate())) Close();
    }
}
