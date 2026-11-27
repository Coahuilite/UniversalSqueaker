using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FerriteLib.UiKit.Kernel;
using UniversalSqueaker.UI;
using UnityEngine;

namespace UniversalSqueaker.KernelHostTests;

internal static class InteractionPreservationTests
{
    private static readonly UiLayoutRect View = new(0, 0, 1280, 1800);
    internal static string? ExistingCaseFilter;
    internal static void Run()
    {
        // Selection only: retain every pre-existing scenario/assertion, including obsolete geometry reds.
        if (ExistingCaseFilter == null || ExistingCaseFilter == nameof(HelpScrollAndTheme)) HelpScrollAndTheme();
        if (ExistingCaseFilter == null || ExistingCaseFilter == nameof(PackIdentityAndNativeAction)) PackIdentityAndNativeAction();
        if (ExistingCaseFilter == null || ExistingCaseFilter == nameof(DirectoryNativeActions)) DirectoryNativeActions();
        if (ExistingCaseFilter == null || ExistingCaseFilter == nameof(FallbackCancelLayers)) FallbackCancelLayers();
        if (ExistingCaseFilter == null || ExistingCaseFilter == nameof(TextFitAndHit)) TextFitAndHit();
    }
    private static void HelpScrollAndTheme()
    {
        // Existing scroll-retention stress scene: real translated catalog and a deliberately
        // short Host viewport, not native rendering. WO16 keeps help in a bottom
        // sibling; the business list remains visible and independently scrollable.
        Program.SetTranslatorResolver(Program.ReadKeyedTable("English"));
        var source = new RecordingSettingsSource { RichData = true };
        using var page = new Program.Page(UsKernelSettingsHost.Create(source, Program.Metrics));
        var view = new UiLayoutRect(0, 0, 760, 450);
        // WO16 keeps the business page visible. Use the existing long Output page for the same
        // independent-scroll stress, rather than writing an offset into a hidden compact list.
        page.Host.Bindings.Invoke("go-page", "Output");
        var closed = page.Host.MeasureAndArrange(view.Size); page.Draw(view);
        Program.Check(!closed.RectById.ContainsKey("help-scroll"), "help starts outside home content");
        page.Host.SetScrollPosition("page-Output-scroll", new UiLayoutPoint(0, 60)); page.Draw(view);
        UiLayoutPoint content = page.Host.GetScrollPosition("page-Output-scroll");
        int revision = page.Host.Session.ContentRevision;
        Program.Press(page, view, "topic-link");
        Program.Check(source.ViewState.Page == "Output" && source.ViewState.HelpPanelOpen && page.Host.Session.ContentRevision > revision, "real page-help hit opens bottom help without leaving Output");
        // The new current-text contract no longer invents catalog-max overflow for a short overview.
        // Use the shipped long activity explanation for the original independent-scroll stress.
        page.Host.Bindings.Invoke("explain-topic", "us/basic-tuning/activity");
        page.Draw(view); var open = page.Host.MeasureAndArrange(view.Size);
        Program.Check(open.RectById["page-root"].Width == closed.RectById["page-root"].Width
            && open.Viewports["help-scroll"].Width == closed.RectById["business-body"].Width, "help never widens the window content");
        Program.Check(open.RectById.ContainsKey("page-Output-scroll") && !closed.RectById.ContainsKey("help-scroll")
            && open.RectById["help-drawer"].Height <= (closed.RectById["business-body"].Height + .05f) / 3f
            && open.RectById["business-body"].YMax <= open.RectById["help-drawer"].Y + .05f,
            "WO16: zero closed reservation; help uses at most one third of the body budget without covering it");
        page.Host.SetScrollPosition("help-scroll", new UiLayoutPoint(0, 90)); page.Draw(view);
        UiLayoutPoint help = page.Host.GetScrollPosition("help-scroll");
        UiNode helpNode = page.Host.Session.GetNodeByElementId("help-scroll")!;
        Program.Check(content.Y > 0 && help.Y > 0 && content != help, "body and help really hold independent nonzero scroll: content=" + content.Y + " help=" + help.Y);
        Program.Press(page, view, "help-close"); page.Draw(view);
        page.Host.Bindings.Invoke("explain-topic", "us/basic-tuning/activity"); page.Draw(view);
        Program.Check(ReferenceEquals(helpNode, page.Host.Session.GetNodeByElementId("help-scroll"))
            && page.Host.GetScrollPosition("help-scroll") == help && page.Host.GetScrollPosition("page-Output-scroll") == content, "close/open retains help node and both scroll positions: node=" + ReferenceEquals(helpNode, page.Host.Session.GetNodeByElementId("help-scroll")) + " help=" + help.Y + "->" + page.Host.GetScrollPosition("help-scroll").Y + " body=" + content.Y + "->" + page.Host.GetScrollPosition("page-Output-scroll").Y);
        var before = page.Host.MeasureAndArrange(view.Size);
        var colour = page.Host.StyleResolver.Baseline[UiPaletteRole.Accent];
        UsKernelSettingsHost.ApplySwatchLive(new GameSettings(), page.Host, UsTheme.ChromeTheme, "royalty"); page.Draw(view);
        var after = page.Host.MeasureAndArrange(view.Size);
        Program.Check(before.RectById.Count == after.RectById.Count && before.RectById.All(pair => after.RectById.TryGetValue(pair.Key, out var rect) && rect == pair.Value), "live theme changes zero actual arranged rects");
        Program.Check(page.Host.StyleResolver.Baseline[UiPaletteRole.Accent] != colour
            && page.Host.GetScrollPosition("help-scroll") == help && page.Host.GetScrollPosition("page-Output-scroll") == content, "theme really repaints while preserving independent scroll");
        // Outside the actual button must not toggle it; the following real press closes it once.
        var toggle = Program.WindowRect(page, view, "help-close");
        Program.Click(page, view, new UiLayoutRect(toggle.XMax + 100, toggle.Y, 2, toggle.Height));
        Program.Check(source.ViewState.HelpPanelOpen && source.ViewState.Page == "Output", "outside Close hit does not close or navigate");
        Program.Click(page, view, toggle);
        Program.Check(!source.ViewState.HelpPanelOpen && source.ViewState.Page == "Output", "inside Close hit closes exactly its own panel");
        Program.SetTranslatorResolver(null);
    }
    private static void PackIdentityAndNativeAction()
    {
        var source = new RecordingSettingsSource { RichData = true, IncludeRosterPackCatalog = true,
            IncludeEditablePackTargets = true, MirrorTuningWrites = true };
        using var page = new Program.Page(UsKernelSettingsHost.Create(source, Program.Metrics));
        var state = source.ViewState;
        var host = page.Host;
        source.RevisionSource = () => host.Session.ContentRevision;
        Program.Press(page, View, "browse-packs");
        string Key(string identity) => BitConverter.ToString(System.Text.Encoding.UTF8.GetBytes(identity)).Replace("-", "");
        const string pack = "us.sang";
        string raceKey = Key(pack + "\nhuman"), xenoKey = Key(pack + "\nhuman|sanguophage");
        string race = "b-pack-target-switch#" + raceKey, xeno = "b-pack-target-switch#" + xenoKey;
        int revision = host.Session.ContentRevision;
        Program.Press(page, View, "b-pack-contents#" + Key(pack));
        Program.Check(state.SelectedPackKey == pack && state.DetailOpen && host.Session.ContentRevision == revision + 1,
            "one materialized pack button activation opens the named pack exactly once");
        Program.Press(page, View, race);
        Program.Check(source.PackWriteCount == 1 && source.LastPackKey == pack && source.LastPackScope == SqueakVoicePackScope.Race
            && source.LastPackRace == "human" && source.LastPackTarget == "" && source.LastPackEnabled == true, "actual row switch writes one exact Race identity");
        UiNode held = host.Session.GetNodeByElementId(race)!;
        bool RaceFirst() => Program.WindowRect(page, View, race).Y < Program.WindowRect(page, View, xeno).Y;
        bool raceFirst = RaceFirst();
        source.ReversePackOrder = true; host.Invalidate(); page.Draw(View);
        Program.Check(RaceFirst() != raceFirst && ReferenceEquals(held, host.Session.GetNodeByElementId(race)),
            "materialized switches change visual order and retain keyed node identity");
        Program.Press(page, View, xeno);
        Program.Check(source.PackWriteCount == 2 && source.LastPackKey == pack && source.LastPackScope == SqueakVoicePackScope.Xenotype
            && source.LastPackRace == "human" && source.LastPackTarget == "sanguophage" && source.LastPackEnabled == false,
            "reordered same-pack Xeno switch writes its own exact target once");
        string Enabled(string key) => UsWriteBindings.ItemKey("b-pack-target-keys", key, "enabled");
        Program.Check(host.Bindings.Get<bool>(Enabled(raceKey)) && !host.Bindings.Get<bool>(Enabled(xenoKey)),
            "Xeno write reads back independently and leaves neighboring Race enabled");
        host.Bindings.Set("b-pack-sheet-query", "human");
        foreach (var target in new[] { (raceKey, "", 1, SqueakVoicePackScope.Race), (xenoKey, "sanguophage", 2, SqueakVoicePackScope.Xenotype) })
        {
            Program.Press(page, View, "b-pack-target-edit#" + target.Item1);
            Program.Check(source.LastSelectedScope == target.Item4 && source.LastSelectedRace == "human" && source.LastSelectedTarget == target.Item2
                && state.Page == "Behavior" && state.TuningLayer == target.Item3 && state.TuningRaceDefName == "human" && state.TuningXenotypeDefName == target.Item2,
                "edit opens exact behavior layer and target after reorder: " + target.Item4);
            Program.Press(page, View, "b-back-to-pack");
            Program.Check(state.Page == "Voices" && state.DetailOpen && !state.BrowseDefinitions && state.SelectedPackKey == pack
                && state.PackSheetQuery == "human" && state.PackSheetPage == 0, "return restores the same filtered pack sheet");
        }
    }
    private static Fl08PublicObservation.PaintedControl[] Geometry(Program.Page page, string id)
    {
        page.Host.Session.SetScrollTarget(id);
        page.Draw(View, EventType.MouseUp, new UiLayoutPoint(-1000, -1000));
        var result = page.Observation.Controls.ToArray();
        Program.Check(result.Length != 0, "complete public execution control-allocation observation " + id);
        return result;
    }
    private static string ItemId(string name, string identity) => name + "#"
        + BitConverter.ToString(System.Text.Encoding.UTF8.GetBytes(identity)).Replace("-", "");

    private static void DirectoryNativeActions()
    {
        var source = new RecordingSettingsSource { RichData = true, IncludeDirectoryTargets = true, SeedRaceBoard = new[] {
            RecordingSettingsSource.SeedRow("pig", "Domestic pig", racePacks: 1, supplyKeys: new[] { "us.pig" }, quickKey: "us.pig", quickScope: "Race"),
            RecordingSettingsSource.SeedRow("human", "Human", racePacks: 1, supplyKeys: new[] { "us.sang2" }, quickKey: "us.sang2", quickScope: "Race")
        }};
        using var page = new Program.Page(UsKernelSettingsHost.Create(source, Program.Metrics));
        page.Host.Bindings.Set("b-range", "All");
        var state = source.ViewState;
        string Switch(string race) => ItemId("b-roster-switch", race);
        string Body(string race) => ItemId("b-roster-hit", race);
        string Open(string race, string pack) => ItemId("b-target-pack-view", race + "\n" + pack);
        Program.Check(Program.WindowRect(page, View, Switch("pig")).Y < Program.WindowRect(page, View, Switch("human")).Y,
            "the Human action is on the second materialized race row");
        Program.Press(page, View, Body("pig"));
        Program.WindowRect(page, View, Open("pig", "us.pig"));
        Program.Press(page, View, Switch("human"));
        Program.Check(source.PackWriteCount == 1 && source.LastPackScope == SqueakVoicePackScope.Race
            && source.LastPackRace == "human" && source.LastPackTarget == "" && source.LastPackKey == "us.sang2" && source.LastPackEnabled == true
            && state.HighlightedTarget == "pig" && source.LastMode == null, "non-first row switch writes its named pack once and leaves the selected neighbor and mode intact");
        var rows = source.BuildView().Roster;
        Program.Check(!rows.Single(x => x.Race == "pig").Domain.Packs.Single().IsSelected && rows.Single(x => x.Race == "human").Domain.Packs.Single().IsSelected,
            "both neighboring domain selections read back independently");
        Program.Press(page, View, Body("human"));
        Program.Press(page, View, Open("human", "us.sang2"));
        Program.Check(state.Page == "Voices" && !state.BrowseDefinitions && state.SelectedPackKey == "us.sang2" && state.DetailOpen && state.HighlightedTarget == "human"
            && source.PackWriteCount == 1 && source.LastMode == null, "second directory row opens its exact pack without writing selections or mode");
        Program.WindowRect(page, View, ItemId("b-pack-target-switch", "us.sang2\nhuman"));
    }

    private static void FallbackCancelLayers()
    {
        const string race = "RaceA", action = "us.core/Call";
        var source = new RecordingSettingsSource { RichData = true, FallbackTableAutoRace = race,
            SampleFallbackEntries = new[] { new FallbackEntryView(action, "Call", "", "", FallbackEntryView.Unset) } };
        source.ViewState.WideLayout = WindowChromeLayout.UsesWideLayout(View.Width, View.Height);
        using var page = new Program.Page(UsKernelSettingsHost.Create(source, Program.Metrics));
        Program.Press(page, View, "tools-link");
        Program.Press(page, View, "nav-Fallback");
        Program.Press(page, View, ItemId("b-source-hit", race));
        Program.Press(page, View, ItemId("b-source-hit", race + "\n" + action));
        var state = source.ViewState;
        Program.Check(state.FallbackSelectedRace == race && state.FallbackSelectedEntryAction == action, "actual table and entry clicks select exact identities");
        var geometry = Geometry(page, "b-final-table-controls");
        var inputs = geometry.Where(x => x.ElementId == "b-final-table-controls").ToArray();
        Program.Check(inputs.Length > 1, "actual fallback browser exposes interactive controls");
        Program.Click(page, View, inputs.Single(x => x.ControlKey.Contains("table-group")).Rect);
        Program.Check(page.Host.Session.OpenPopupId != null && page.Host.TryHandleCancel(), "fallback popup gets first Cancel"); page.Draw(View);
        Program.Check(page.Host.Session.OpenPopupId == null && state.FallbackSelectedRace == race && state.FallbackSelectedEntryAction == action,
            "closing popup leaves table and entry selected");
        Program.Check(page.Host.TryHandleCancel(), "next Cancel reaches actual fallback entry layer"); page.Draw(View);
        Program.Check(state.FallbackSelectedEntryAction.Length == 0 && !state.FallbackTableCanceled && source.BuildView().FallbackSelectedRace == race, "entry return leaves selected table");
        Program.Check(page.Host.TryHandleCancel(), "next Cancel reaches fallback table layer"); page.Draw(View);
        Program.Check(state.FallbackTableCanceled && state.FallbackSelectedRace.Length == 0 && source.BuildView().FallbackSelectedRace.Length == 0
            && source.FallbackDeleteCalls == 0 && source.FallbackRestoreCalls == 0 && source.LastFallbackCreatedRace == null
            && source.FallbackEntryWriteCount == 0 && source.LastFallbackEntrySound == null && source.PackWriteCount == 0,
            "fallback returns leave table released and write no table/config/audio business values");
        Program.Check(page.Host.TryHandleCancel() && state.Page == "Voices", "declined fallback returns to its originating page without a hidden extra layer");
        page.Host.Dispose();
        Program.Check(!page.Host.Session.IsActive && page.Host.Session.OpenPopupId == null && page.Host.Session.ActiveEditNode == null,
            "host close releases popup/editor state");
    }
    private static void TextFitAndHit()
    {
        foreach (string language in new[] { "English", "ChineseSimplified" })
        {
            Program.SetTranslatorResolver(Program.ReadKeyedTable(language));
            var source = new RecordingSettingsSource { RichData = true, BuildIdentityOverride = "0.6.0+deliberately-long-current-build-identity-for-overflow", SaveStatusOverride = "Failed", IsDirtyOverride = true };
            var reports = new List<UiOverflowReport>();
            UiFitAudit.Reset(); UiFitAudit.Attach(Program.Metrics, reports.Add); UiFitAudit.Enabled = true;
            try
            {
                using var page = new Program.Page(UsKernelSettingsHost.Create(source, Program.Metrics));
                var view = new UiLayoutRect(0, 0, 800, 560); // Compact WO: 864x640 minus FL chrome/insets, not native rendering.
                page.Draw(view);
                Program.Press(page, view, "topic-link");
                page.Draw(view);
                var affected = reports.Where(r => r.ElementPath.Contains("help-panel") || r.ElementPath.Contains("kernel-policy-note") || r.ElementPath.EndsWith("/footer", StringComparison.Ordinal)).ToArray();
                Program.Check(affected.Length == 0, language + " actual long footer and help bands fit measured text: " + string.Join("|", affected.Select(x => x.ElementPath + ":" + x.Needed + "/" + x.Available)));
                var layout = page.Host.MeasureAndArrange(view.Size);
                Program.Check(layout.RectById["help-title"].XMax <= layout.RectById["help-close"].X + .05f
                    && layout.RectById["help-close"].Height == 30
                    && layout.RectById["help-scroll"].YMax <= layout.RectById["footer-band"].Y + .05f,
                    "actual fixed help title/Close hit bands and independently wrapped footer do not overlap");
                int prior = reports.Count;
                UiThemeDraw.Label(page.Execution, new UiLayoutRect(0, 0, 2, 2), "positive overflow control", UsTheme.Surface(), singleLine: true);
                Program.Check(reports.Count > prior, "text-fit guard detects real undersized paint positive control");
            }
            finally { UiFitAudit.Enabled = false; UiFitAudit.Detach(); }
        }
        Program.SetTranslatorResolver(null);
    }
}
