using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using FerriteLib.UiKit.Kernel;
using UniversalSqueaker.UI;
using UnityEngine;
using Verse;

namespace UniversalSqueaker.KernelHostTests;

/// <summary>Fixed FL consumer tests. Native operations use the actual VerseUiExecution from the
/// selected DLL against identified platform doubles. No private static FL control override exists.</summary>
internal static partial class Program
{
    internal const string Scope = "coahuilite.universalsqueaker";
    internal static readonly StubMetrics Metrics = new();
    private static int assertions;
    private static string? lane;
    internal static string? ExistingCaseFilter;
    private static readonly UiLayoutRect View = new(0, 0, 1000, 1200);
    private static string Repository => FindRepository();
    private static int Main(string[] args)
    {
        Console.WriteLine("ENTRY current fixed-FL consumer ARGS=[" + string.Join(",", args) + "]");
        Console.WriteLine("FL=" + typeof(UiHost).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
        Console.WriteLine("US=" + typeof(SqueakerMod).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) => e.Name.StartsWith("0Harmony", StringComparison.Ordinal)
            ? typeof(SqueakerMod).BaseType!.Assembly : null;
        AppDomain.CurrentDomain.FirstChanceException += (_, e) =>
        {
            if (e.Exception.GetType().Name == "UiRequestFailure" || e.Exception is UiReactiveFault)
                Console.WriteLine("REQUEST-FIRST-CHANCE " + e.Exception);
        };
        try
        {
            typeof(GameSettings).Assembly.GetType("UniversalSqueaker.GameRuntime", true)!
                .GetMethod("InitializeMainThread", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, null);
            if (args.Length != 0 && args[0].StartsWith("--lane=", StringComparison.Ordinal)) lane = args[0].Substring(7);
            else if (args.Length != 0 && args[0] != "--fixed-fl") throw new Exception("Unknown test mode");
            if (lane != null && lane.StartsWith("existing-", StringComparison.Ordinal))
            {
                ExistingCaseFilter = lane.Substring("existing-".Length);
                lane = "existing diagnostics";
                Console.WriteLine("EXISTING CASE FILTER=" + ExistingCaseFilter);
            }
            if (lane != null && lane.StartsWith("preservation-", StringComparison.Ordinal))
            {
                InteractionPreservationTests.ExistingCaseFilter = lane.Substring("preservation-".Length);
                lane = "preservation:";
            }
            string expectedCarrier = typeof(SqueakerMod).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .Single(attribute => attribute.Key == "FerriteLib.SHA256").Value!;
            using (var carrierBytes = File.OpenRead(typeof(UiHost).Assembly.Location))
            using (var digest = System.Security.Cryptography.SHA256.Create())
                Check(BitConverter.ToString(digest.ComputeHash(carrierBytes)).Replace("-", "") == expectedCarrier,
                    "actual loaded FL DLL matches the product compiler-reference receipt");
            Run("manifest / voice management and secondary pages / bilingual help / geometry", WorkspaceAndResources);
            Run("ordinary getters / held property views / native Live and retained draft", EditingAndProperties);
            Run("typed choices / explicit and empty help / source and15passes / no sink", HelpAndTypedChoices);
            Run("full binding proxy / same-Host backing change", ProxyCapabilities);
            Run("real confirmation window / cancel zero / confirm once", Confirmation);
            Run("overlay execution lifetime / separate hosts / image ownership", OverlayAndImages);
            Run("Eat and Select actual production read-model", () => { DbEatUiTests.Run(); DcSelectUiTests.Run(); });
            Run("preservation: help scroll/theme geometry/fallback/list identities/text hit", InteractionPreservationTests.Run);
            Run("existing diagnostics panel lane (round-9 contract)", DiagnosticsPanelLaneTests.RunAll);
            Run("existing preset rows compose through the shared row band (R4-B)", PresetRowsComposeThroughTheSharedBand);
            Run("roots / RichDynamicDataMeasureAndDraw", RichDynamicDataMeasureAndDraw);
            Run("roots / CompositeDropdownPublishesCoveringRect", CompositeDropdownPublishesCoveringRect);
            Run("roots / TypedScopeChoiceCommitsTheValue", TypedScopeChoiceCommitsTheValue);
            Run("roots / LongAuthorFilterTruncatesTheDisplayOnly", LongAuthorFilterTruncatesTheDisplayOnly);
            Run("roots / PopupOverflowReportCarriesElementIdentity", PopupOverflowReportCarriesElementIdentity);
            Run("roots / PopupWidthFollowsWidestOptionThenViewport", PopupWidthFollowsWidestOptionThenViewport);
            Run("roots / OverlayDrawFailureDoesNotDoubleReserveRow", OverlayDrawFailureDoesNotDoubleReserveRow);
            Run("roots / SettingsWindowShellCarriesTheFailureContract", SettingsWindowShellCarriesTheFailureContract);
            Run("old-v4 / DistanceAndPresetsAtTheRealBoxes", V4RemainingLaneTests.DistanceAndPresetsAtTheRealBoxes);
            if (ran == 0) throw new Exception("No matching test group: " + lane);
            Console.WriteLine("PASS " + assertions + " fixed-FL consumer assertions; platform doubles, not native game/Config acceptance");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        finally { Fl08PublicObservation.DisposeExecutions(); SetTranslatorResolver(null); Event.current = null; }
    }
    private static int ran;
    private static void Run(string name, Action action)
    {
        if (lane != null && name.IndexOf(lane, StringComparison.OrdinalIgnoreCase) < 0) return;
        ran++; Console.WriteLine("BEGIN " + name); action(); Console.WriteLine("PASS " + name);
    }
    internal static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
        assertions++; Console.WriteLine("OK " + message);
    }
    internal sealed class Page : IDisposable
    {
        internal readonly UiHost Host;
        internal readonly VerseUiExecution Execution;
        internal readonly Fl08PublicObservation.PaintedControlExecution Observation;
        private readonly bool traceLayoutWork = Environment.GetEnvironmentVariable("US_TRACE_EXISTING_LAYOUT") == "1";
        private long loggedTiming;
        internal Page(UiHost host, VerseUiExecution? execution = null)
        {
            Host = host; Execution = execution ?? new VerseUiExecution(); Observation = new(host, Execution);
            if (traceLayoutWork) { Host.Diagnostics.TimingSampleFrames = 1; Host.Diagnostics.TimingEnabled = true; }
        }
        internal void Draw(UiLayoutRect viewport, EventType phase = EventType.Repaint, UiLayoutPoint? pointer = null)
        {
            Event? previous = Event.current;
            try
            {
                Event.current = new Event { type = phase, button = 0, mousePosition = VerseUiExecution.Point(pointer ?? new UiLayoutPoint(-1000, -1000)) };
                Observation.BeginPass();
                UsKernelSettingsHost.PreparePage(Host, viewport.Size);
                Host.DrawFrame(viewport, Execution.CaptureFrame(), Observation);
                NoTrips(Host);
                if (traceLayoutWork)
                {
                    // Observe the existing calls only. Older fixed carriers do not expose work totals.
                    foreach (var found in Host.Diagnostics.Snapshot())
                    {
                        if (found.Sequence <= loggedTiming) continue;
                        loggedTiming = found.Sequence;
                        if (found.Kind != UiDiagnosticKind.Timing || !found.Timing.HasValue || found.Timing.Value.Name != "arrange") continue;
                        var timing = found.Timing.Value;
                        Console.WriteLine("EXISTING-LAYOUT host=" + Host.Session.Identity + " afterFrame=" + Host.Session.Frame
                            + " phase=" + phase + " viewport=" + viewport.Width + "x" + viewport.Height
                            + " samples=" + timing.Samples + " ms=" + timing.TotalMilliseconds.ToString("F6", System.Globalization.CultureInfo.InvariantCulture)
                            + " " + (found.Reason.Length == 0 ? "work-total=unavailable" : found.Reason));
                    }
                }
            }
            finally { Event.current = previous; }
        }
        public void Dispose() { try { Host.Dispose(); } finally { Execution.Dispose(); } }
    }
    private static void NoTrips(UiHost host)
    {
        var observation = host.Observe(new UiObservationBudget(512, 32));
        if (observation.Truncated) throw new Exception("Incomplete recovery observation");
        foreach (var node in observation.Nodes)
        {
            string? id = node.Facts.FirstOrDefault(f => f.Name == "identity")?.Value;
            UiNode? actual = id == null ? null : host.Session.GetNodeByElementId(id);
            if (actual != null && host.Session.IsTripped(actual))
            { host.Session.TryGetTripLog(actual, out string diagnostic); throw new Exception(node.Path + ": " + diagnostic); }
        }
    }
    internal static UiLayoutRect WindowRect(Page page, UiLayoutRect view, string id)
    {
        page.Draw(view);
        // ScrollTarget is an arrival request for content, not a way to locate fixed chrome.
        // A header/Close below a business scroller must not arm an unrelated geometric target.
        UiNode? ancestor = page.Host.Session.GetNodeByElementId(id)?.Parent;
        while (ancestor != null && ancestor.Kind != "Scroll") ancestor = ancestor.Parent;
        if (ancestor != null) page.Host.Session.SetScrollTarget(id);
        else page.Host.Session.ClearScrollTarget();
        page.Draw(view);
        var layout = page.Host.MeasureAndArrange(view.Size);
        Check(layout.RectById.ContainsKey(id), "actual completed Release arrangement available");
        Check(layout.VisibleIds.Count(value => value == page.Host.Session.GetNodeByElementId(id)!.Path) == 1, "exact arranged input identity " + id);
        return Fl08PublicObservation.NodeWindowRect(page.Host, page.Host.Session.GetNodeByElementId(id)!);
    }
    internal static void Click(Page page, UiLayoutRect view, UiLayoutRect rect)
    {
        Action<string>? priorTrace = page.Host.Session.Controls.Trace;
        page.Host.Session.Controls.Trace = text => { priorTrace?.Invoke(text); Console.WriteLine("CONTROL " + text); };
        try
        {
        var point = rect.Center;
        page.Draw(view, EventType.MouseDown, point);
        Console.WriteLine("GESTURE down rect=" + rect + " capture=" + page.Host.Session.Interactions.CaptureOwner?.Node + " native=" + GUIUtility.hotControl);
        if (page.Host.Diagnostics.TryGetGeometrySnapshot(out var down) && down != null)
            foreach (var input in down.Inputs.Where(x => x.Rect.Contains(point))) Console.WriteLine("INPUT " + input.ElementId + " " + input.Rect + " " + input.Verdict + " " + input.EventBefore + "->" + input.EventAfter);
        page.Draw(view, EventType.MouseUp, point);
        if (page.Host.Diagnostics.TryGetGeometrySnapshot(out var up) && up != null)
            foreach (var input in up.Inputs.Where(x => x.Rect.Contains(point))) Console.WriteLine("INPUT-UP " + input.ElementId + " " + input.Rect + " " + input.Verdict + " " + input.EventBefore + "->" + input.EventAfter);
        }
        finally { page.Host.Session.Controls.Trace = priorTrace; }
    }
    internal static void Press(Page page, UiLayoutRect view, string id) => Click(page, view, WindowRect(page, view, id));
    private static void WorkspaceAndResources()
    {
        var assembly = typeof(UsKernelSettingsHost).Assembly;
        XDocument settingsManifest;
        using (Stream stream = assembly.GetManifestResourceStream("UniversalSqueaker.UI.Layout.Schema2.xml")!)
            settingsManifest = XDocument.Load(stream);
        foreach (string resource in new[] { "Layout.Schema2.xml", "Layout.Overlay.Schema2.xml", "Layout.RemixConfirm.Schema2.xml" })
        {
            using Stream stream = assembly.GetManifestResourceStream("UniversalSqueaker.UI." + resource)!;
            Check(stream != null, "real embedded " + resource);
            using var reader = new StreamReader(stream!);
            string xml = reader.ReadToEnd();
            Check(!xml.Contains("HelpKey=") && !xml.Contains("VisibleKey=") && !xml.Contains("PayloadKey="), "resource uses actual Ref/Bind vocabulary " + resource);
            UiLayoutManifest.Parse(xml);
        }
        foreach (string language in new[] { "English", "ChineseSimplified" })
        {
            var table = ReadKeyedTable(language); SetTranslatorResolver(table);
            // Same two layout scenarios and five destinations as before. WO r3 moves Overview's
            // directory into Voices and the low-frequency workspaces into explicit secondary pages.
            // Content boxes come from the WO's 1920x1080 and 1024x768 logical-screen examples.
            foreach ((float width, float height) in new[] { (1216f, 720f), (800f, 560f) })
            {
            var source = new RecordingSettingsSource { RichData = true };
            source.ViewState.WideLayout = width == 1216f;
            using var page = new Page(UsKernelSettingsHost.Create(source, Metrics));
            Check(page.Host.Session.HelpGracePasses == 0, "normal page-state help uses fresh claims and US reading-hold " + language);
            foreach ((string destination, bool definitions) in new[] { ("Voices", true), ("Voices", false), ("Behavior", false), ("Presets", false), ("Diagnostics", false) })
            foreach (bool help in new[] { false, true })
            {
                var view = new UiLayoutRect(0, 0, width, height);
                // WO r7 retains B's two existing groups, not an obsolete seven-tab strip.
                // Walk each group's actual buttons in the same scene, then return to its destination.
                bool destinationsReached = true;
                string groupId = destination == "Diagnostics" ? "system-nav" : "tuning-nav";
                XElement group = settingsManifest.Descendants().Single(element => (string?)element.Attribute("Id") == groupId);
                string[] destinations = group.Elements().Select(element => ((string)element.Attribute("Id")!).Substring(4)).ToArray();
                if (destination != "Voices")
                {
                    Press(page, view, destination == "Diagnostics" ? "system-link" : "tools-link");
                    foreach (string name in destinations)
                    {
                        Press(page, view, "nav-" + name);
                        destinationsReached &= source.ViewState.Page == name;
                    }
                    Press(page, view, "nav-" + destination);
                }
                else Press(page, view, "nav-Voices");
                page.Host.Bindings.TryInvokeCommand(definitions ? "browse-definitions" : "browse-packs");
                if (help)
                {
                    // Same help-open scenario, now the WO IMP-2 current-page follow entry.
                    // A prior real field hover cannot choose the page-help destination.
                    if (destination == "Voices")
                        page.Draw(view, EventType.Repaint, WindowRect(page, view, "packs-keyword").Center);
                    Press(page, view, "topic-link");
                }
                page.Draw(view);
                UiLayoutSnapshot layout = page.Host.MeasureAndArrange(view.Size);
                if (Environment.GetEnvironmentVariable("US_TRACE_EXISTING_LAYOUT") == "1")
                {
                    string identity = "host=" + page.Host.Session.Identity + " frame=" + page.Host.Session.Frame
                        + " language=" + language + " viewport=" + width + "x" + height
                        + " destination=" + destination + " definitions=" + definitions + " help=" + help;
                    foreach (var pair in layout.RectById)
                        Console.WriteLine("EXISTING-GEOMETRY " + identity + " kind=rect id=" + pair.Key + " rect=" + pair.Value);
                    foreach (var pair in layout.Viewports)
                    {
                        var node = page.Host.Session.GetNodeByElementId(pair.Key);
                        UiLayoutPoint? position = node == null ? null : page.Host.Session.GetScrollPosition(node);
                        Console.WriteLine("EXISTING-GEOMETRY " + identity + " kind=viewport id=" + pair.Key + " rect=" + pair.Value
                            + " scroll=" + (position.HasValue ? "(" + position.Value.X + "," + position.Value.Y + ")" : "unavailable"));
                    }
                    foreach (var pair in layout.ScrollContents)
                        Console.WriteLine("EXISTING-GEOMETRY " + identity + " kind=content id=" + pair.Key + " rect=" + pair.Value);
                }
                // WO16: optional bottom sibling, not a replacement page. Header/close remain fixed.
                bool contentPresent = (help ? new[] { "page-root", "header-band", "page-title", "business-body", "help-drawer", "help-header", "help-close", "help-scroll", "help-panel", "footer-band", "footer" }
                    : new[] { "business-body", "footer-band" })
                    .All(id => layout.RectById.TryGetValue(id, out var rect) && rect.Width > 0 && rect.Height > 0);
                if (destination != "Voices")
                {
                    // Derive equal cells and wrapping from the declared group, its cap/gap and
                    // the current parent's available width, independently of the button output.
                    int columns = (int)group.Attribute("Cols")!;
                    float gap = (float)group.Attribute("Gap")!;
                    float groupWidth = Math.Min((float)group.Attribute("MaxWidth")!, layout.RectById["tool-nav"].Width);
                    float expectedWidth = (groupWidth - gap * (columns - 1)) / columns;
                    var tabs = destinations
                        .Select(name => layout.RectById["nav-" + name]).ToArray();
                    contentPresent &= destinationsReached && tabs.Select((rect, index) =>
                        Math.Abs(rect.Width - expectedWidth) < .01f
                        && Math.Abs(rect.X - tabs[0].X - index % columns * (expectedWidth + gap)) < .01f
                        && Math.Abs(rect.Y - tabs[0].Y - index / columns * (tabs[0].Height + gap)) < .01f
                        && rect.X >= layout.RectById[groupId].X - .01f
                        && rect.X + rect.Width <= layout.RectById[groupId].X + groupWidth + .01f).All(value => value);
                }
                Check(contentPresent && layout.RectById["footer"].Width > 0, language + "/" + width + "/" + destination + "/definitions=" + definitions + "/help=" + help + " actual grouped equal-cell layout and destinations; help-height=" + (help ? layout.RectById["help-drawer"].Height : 0));
                page.Draw(view);
                bool visible = layout.RectById.ContainsKey("help-panel") && layout.RectById.ContainsKey("help-scroll");
                bool followsPage = source.ViewState.Page == destination;
                if (help)
                {
                    string pinned = page.Host.Bindings.Get<string>("pinned-help-ref");
                    string displayed = page.Host.Bindings.Get<string>("help-display-ref");
                    string expected = destination switch { "Behavior" => "us/scope-tree", "Presets" => "us/preset-list",
                        "Diagnostics" => "us/diagnostics", _ => "us/roster" };
                    // The existing reading interval now retains the page overview/latest valid
                    // topic without an implicit pin. Independent explicit-pin/grace lanes stay intact.
                    for (int pass = 0; pass <= 15; pass++) page.Draw(view);
                    followsPage &= pinned == "" && page.Host.Bindings.Get<string>("pinned-help-ref") == ""
                        && displayed == expected && page.Host.Bindings.Get<string>("help-display-ref") == displayed;
                    page.Host.Bindings.TryInvokeCommand("cancel-help"); page.Draw(view);
                    followsPage &= source.ViewState.Page == destination && !page.Host.MeasureAndArrange(view.Size).RectById.ContainsKey("help-panel");
                    if (destination == "Diagnostics")
                    {
                        Press(page, view, "nav-Voices");
                        followsPage &= source.ViewState.Page == "Voices" && source.ViewState.PageHistory.Count == 0;
                        Press(page, view, "system-link");
                        followsPage &= source.ViewState.Page == "Diagnostics";
                        Press(page, view, "nav-Voices");
                    }
                }
                followsPage &= source.ViewState.PageHistory.Count <= 1;
                Check(visible == help && followsPage, "bottom help preserves the business page, holds readable content without pinning, and closes without changing the return trail");
            }
            Check(page.Host.Manifest.Roots.Count > 0 && page.Host.Bindings.BindingOwner != null, "actual manifest and concrete registry retained");
            }
        }
        SetTranslatorResolver(null);
    }
    private static bool ParseText(string text, out string value) { value = text; return true; }
    private static void EditingAndProperties()
    {
        var source = new RecordingSettingsSource { RichData = true, IncludeRosterPackCatalog = true };
        using var page = new Page(UsKernelSettingsHost.Create(source, Metrics));
        page.Host.Bindings.Invoke("go-page", "Output");
        page.Draw(View);
        var field = page.Host.ElementProperties("global-volume-slider");
        var parent = page.Host.ElementProperties("page-root");
        var metrics = field.ResolvedMetrics; var colours = field.ResolvedColours;
        float original = metrics["RowHeight"].Value;
        Check(metrics.Count == 5 && colours.Count == 30, "ordinary production property views read all geometry and palette roles");
        field.Metric("RowHeight").Set(60); page.Draw(View);
        Check(metrics["RowHeight"].Value == 60 && metrics["RowHeight"].Origin == UiPropertyOrigin.Instance, "held view sees override");
        field.Metric("RowHeight").Set(64); parent.Metric("RowHeight").Set(52); page.Draw(View);
        Check(metrics["RowHeight"].Value == 64 && ReferenceEquals(metrics, field.ResolvedMetrics) && ReferenceEquals(colours, field.ResolvedColours), "same held view sees update and local precedence");
        field.Metric("RowHeight").Remove(); parent.Metric("RowHeight").Set(56); page.Draw(View);
        Check(metrics["RowHeight"].Value == 56, "remove reveals current ancestor");
        parent.Metric("RowHeight").Remove(); page.Draw(View);
        Check(metrics["RowHeight"].Value == original, "remove restores declaration geometry");
        page.Host.Bindings.Invoke("go-home");
        page.Draw(View);
        CurrentRosterEditing(page, source);
        SupportedSearchTextEditing();
    }
    private static void CurrentRosterEditing(Page page, RecordingSettingsSource source)
    {
        Console.WriteLine("O5 current production manifest: packs-keyword / b-query");
        page.Host.Bindings.Invoke("set-tab", "Packs");
        page.Host.Bindings.TryInvokeCommand("browse-packs");
        // This offline source has pack pairs but no loaded native race catalog. Select the
        // supported All scope explicitly; do not mistake an empty default scope for search output.
        page.Host.Bindings.Set("b-range", "All");
        page.Draw(View);
        Check(!page.Host.Bindings.Get<bool>("b-no-results"), "current pack browse starts with actual results");
        Press(page, View, "packs-keyword");
        UiNode node = page.Host.Session.GetNodeByElementId("packs-keyword")!;
        UiWidgetContext ctx = page.Host.CreateContext(View.Width).WithNode(node);
        var editor = ctx.Controls.Editor<string>(ctx, "b-query", v => v, ParseText);
        source.ViewState.RosterPackBrowse.Page = 2;
        InjectText(page, View, " O5-no-such-pack ");
        Check(source.ViewState.RosterPackBrowse.Query == " O5-no-such-pack "
            && source.ViewState.RosterPackBrowse.Page == 0 && page.Host.Bindings.Get<bool>("b-no-results")
            && source.ViewState.RosterBrowse.Query == "" && source.ViewState.SearchText == "" && source.SearchWriteCount == 0,
            "current native Live input updates only the pack browse query, resets its page and filters its results");
        int identity = page.Host.Session.Identity;
        UsKernelSettingsHost.ApplySwatchLive(new GameSettings(), page.Host, UsTheme.ChromeTheme, "blackgold");
        page.Draw(View);
        Check(page.Host.Session.Identity == identity && editor.Draft == " O5-no-such-pack "
            && ReferenceEquals(editor, ctx.Controls.Editor<string>(ctx, "b-query", v => v, ParseText)),
            "current production query retains Host/editor and user draft across the US palette change");
    }
    private static void SupportedSearchTextEditing()
    {
        Console.WriteLine("O5 retained SearchText contract: fixture-authored field, not current production UI");
        var source = new RecordingSettingsSource { RichData = true };
        using var page = new Page(UsKernelSettingsHost.Create(source, Metrics));
        page.Draw(View);
        // No current production field binds search-text. Adopt a separate author definition BEFORE
        // clicking; keep the actual US registry, source route and attached revision owner unchanged.
        page.Host.UpdateDefinition(UiLayoutManifest.Parse("<UiPage Schema=\"2\" Source=\"" + Scope
            + "\"><Widget Id=\"o5-search-text\" Kind=\"input/text-field\" Bind=\"search-text\" Live=\"true\" Height=\"28\" /></UiPage>"));
        Press(page, View, "o5-search-text");
        UiNode node = page.Host.Session.GetNodeByElementId("o5-search-text")!;
        UiWidgetContext ctx = page.Host.CreateContext(View.Width).WithNode(node);
        var editor = ctx.Controls.Editor<string>(ctx, "search-text", v => v, ParseText);
        InjectText(page, View, " LOCAL ");
        Check(source.LastSearchText == " LOCAL " && source.SearchWriteCount == 1, "actual native adapter input publishes ordinary Live once");
        Check(editor.Draft == " LOCAL ", "actual retained editor holds user draft");
        int identity = page.Host.Session.Identity;
        UsKernelSettingsHost.ApplySwatchLive(new GameSettings(), page.Host, UsTheme.ChromeTheme, "blackgold");
        page.Draw(View);
        Check(page.Host.Session.Identity == identity && ReferenceEquals(editor, ctx.Controls.Editor<string>(ctx, "search-text", v => v, ParseText))
            && Enumerable.SequenceEqual(UsSwatchIds.All, new[] { "core", "royalty", "blackgold" }), "three data palettes and live theme switch preserve Host/editor identity");
        page.Host.SetDisplayDemand(false); source.SetSearchText("external"); page.Host.Invalidate();
        page.Host.SetDisplayDemand(true); page.Draw(View);
        Check(editor.Draft == " LOCAL " && editor.Conflict && source.SearchWriteCount == 2, "hide/show retains conflict with actual changed model, no automatic write");
        Press(page, View, "o5-search-text");
        Check(page.Host.TryHandleCancel(), "actual active editor handles Cancel"); page.Draw(View);
        Check(editor.Draft == "external" && source.SearchWriteCount == 2, "Cancel follows latest model and writes zero");
        Press(page, View, "o5-search-text"); source.SearchTransform = value => value.Trim().ToLowerInvariant();
        InjectText(page, View, " NEXT ");
        Check(source.LastSearchRequest == " NEXT " && source.LastSearchText == "next" && source.SearchWriteCount == 3, "request text remains distinct from normalized business model");
        Check(page.Host.TryHandleAccept(), "actual Live confirmation handled"); page.Draw(View);
        Check(editor.Draft == "next" && source.SearchWriteCount == 3, "confirm read-model does not publish Live twice");
    }
    private static void InjectText(Page page, UiLayoutRect view, string text)
    {
        FieldInfo seam = typeof(Widgets).GetField("TextControlOverride", BindingFlags.Public | BindingFlags.Static)!;
        Check(seam != null, "identified platform text double injection exists");
        string focused = GUI.GetNameOfFocusedControl(); bool sent = false;
        seam!.SetValue(null, new Func<Rect, string, string>((_, current) =>
        {
            if (sent || GUI.GetNameOfFocusedControl() != focused || focused.Length == 0 || (string)typeof(GUI).GetField("NextControlName")!.GetValue(null)! != focused) return current;
            sent = true; return text;
        }));
        try { page.Draw(view); Check(sent, "actual focused native text outlet received test input"); }
        finally { seam.SetValue(null, null); }
    }
    private static void HelpAndTypedChoices() => CurrentHelpTests.Run();
    private static void ProxyCapabilities() => BindingProxyTests.Run();
    private static void Confirmation()
    {
        int writes = 0;
        var stack = new WindowStack();
        UsConfirmWindow flow = UsConfirmWindow.Open("Question", "Same pending target", "Confirm", () => writes++, stack)!;
        UiWindowHost window = flow.OpenedWindow!;
        UiHost? host = null; window.HostAttached += value => host = value;
        Event.current = new Event { type = EventType.Repaint, mousePosition = new Vector2(-1000, -1000) };
        window.DoWindowContents(new Rect(0, 0, 500, 400));
        Check(host != null && window.Session == host.Session, "actual US confirmation UiPageWindow attaches real Host via its owned execution");
        Check(writes == 0, "opening/painting confirmation writes zero");
        // Drive the native window boundary, not a second manually constructed policy/table.
        window.OnCancelKeyPressed();
        Check(writes == 0, "native window Cancel writes zero");
        flow = UsConfirmWindow.Open("Question", "Same pending target", "Confirm", () => writes++, new WindowStack())!;
        window = flow.OpenedWindow!; host = null; window.HostAttached += value => host = value;
        Event.current = new Event { type = EventType.Repaint, mousePosition = new Vector2(-1000, -1000) };
        window.DoWindowContents(new Rect(0, 0, 500, 400));
        window.DoWindowContents(new Rect(0, 0, 500, 400));
        var confirmNode = host!.Session.GetNodeByElementId("confirm-yes");
        Check(confirmNode != null && confirmNode.IsArranged, "window-executed confirmation exposes completed public arrangement");
        var rect = Fl08PublicObservation.NodeWindowRect(host, confirmNode!);
        foreach (EventType phase in new[] { EventType.MouseDown, EventType.MouseUp })
        {
            Event.current = new Event { type = phase, button = 0, mousePosition = VerseUiExecution.Point(rect.Center) };
            window.DoWindowContents(new Rect(0, 0, 500, 400));
        }
        Check(writes == 1, "actual confirmation native press/release commits exactly once");
        flow.DialogBindings.Invoke("confirm-yes");
        Check(writes == 1, "answered confirmation cannot commit twice");
        var remix = new RemixConfirmationFlow(new WindowStack(), Metrics);
        Check(remix.RequestRemix(() => writes++), "actual two-step Remix request stages");
        remix.DialogBindings.Invoke("confirm-continue"); Check(writes == 1 && remix.Step == 2, "Remix step1 writes zero");
        remix.DialogBindings.Invoke("confirm-cancel"); Check(writes == 1 && remix.Step == 0, "Remix cancel writes zero");
        remix.RequestRemix(() => writes++); remix.DialogBindings.Invoke("confirm-continue"); remix.DialogBindings.Invoke("confirm-enable");
        Check(writes == 2 && remix.Step == 0, "actual Remix final confirmation writes once");
    }
    private static void OverlayAndImages()
    {
        var source = new RecordingOverlaySource();
        using var controller = new UsKernelOverlayController(source);
        Event.current = new Event { type = EventType.Repaint };
        float y = 500;
        Check(controller.TryDraw(12, 260, ref y) && y == 474 && controller.IsActive, "actual overlay captures frame and draws through owned execution");
        var execField = typeof(UsKernelOverlayController).GetField("execution", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var first = execField.GetValue(controller);
        y = 500; controller.TryDraw(12, 260, ref y);
        Check(ReferenceEquals(first, execField.GetValue(controller)), "overlay does not recreate execution each pass");
        source.Enabled = false; controller.Maintain();
        Check(!controller.IsActive && execField.GetValue(controller) == null, "overlay hides and releases execution");
        source.Enabled = true; controller.Maintain();
        Check(controller.IsActive && !ReferenceEquals(first, execField.GetValue(controller)), "overlay reopen owns a fresh execution");
        source.MapPresent = false; controller.Maintain(); Check(!controller.IsActive, "map-gone closes overlay");
        using var execution = new VerseUiExecution();
        var texture = new Texture2D(18, 24);
        UiImage image = execution.Images.Add(texture);
        var recording = new RecordingSettingsSource { RichData = true, XenotypeIcon = image };
        using var page = new Page(UsKernelSettingsHost.Create(recording, Metrics), execution);
        page.Host.Bindings.Invoke("set-tab", "Presets"); page.Draw(View);
        var textures = (IList)typeof(GUI).GetField("DrawTextureTextures")!.GetValue(null)!;
        Check(textures.Cast<object>().Any(value => ReferenceEquals(value, texture)), "actual neutral preset row paints its execution-scoped native image");
        execution.Images.Release(image);
        Check(texture.width == 18 && texture.height == 24, "image reference release does not destroy supplier texture");
    }
    internal static Dictionary<string, string> ReadKeyedTable(string language)
    {
        var table = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string file in Directory.GetFiles(Path.Combine(Repository, "1.6", "Languages", language, "Keyed"), "*.xml"))
            foreach (var item in XDocument.Load(file).Root!.Elements()) table[item.Name.LocalName] = item.Value;
        return table;
    }
    internal static void SetTranslatorResolver(Dictionary<string, string>? table)
    {
        FieldInfo field = typeof(Translator).GetField("Resolve", BindingFlags.Public | BindingFlags.Static)!;
        field.SetValue(null, table == null ? null : new Func<string, string>(key => table.TryGetValue(key, out string? value) ? value : key));
        // IUiTranslation requires a changed revision when resolved text may differ. The old
        // constant-zero double let Draw change language without arranging the new text bands.
        translationRevision++;
    }
    private static string FindRepository()
    {
        string current = Directory.GetCurrentDirectory();
        while (!File.Exists(Path.Combine(current, "About", "About.xml"))) current = Directory.GetParent(current)?.FullName ?? throw new Exception("Run from US repository");
        return current;
    }
    internal sealed class StubMetrics : ITextMetrics
    {
        public float MeasureText(string text, UiFont font, float width) => Math.Max(1, (int)Math.Ceiling(MeasureWidth(text, font) / Math.Max(1, width))) * (font == UiFont.Tiny ? 18 : font == UiFont.Medium ? 30 : 21.33333f);
        public float MeasureWidth(string text, UiFont font) => (text ?? "").Sum(c => c >= 0x2e80 ? 1f : .5f) * (font == UiFont.Tiny ? 12 : font == UiFont.Medium ? 18 : 16);
    }
    private static int translationRevision;
    internal sealed class StubTranslation : IUiTranslation { public string Translate(string key) => key.Translate(); public int TranslationRevision => translationRevision; }
}
