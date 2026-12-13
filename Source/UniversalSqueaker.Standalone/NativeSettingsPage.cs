using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UniversalSqueaker.UI;
using UnityEngine;
using Verse;

namespace UniversalSqueaker;

// Presentation only. The window submits at most one explicit edit and reads the result back.
// Neither the search nor the current action target is a saved preference.
internal sealed partial class NativeSettingsPage
{
    private enum Page { Packs, Playback, Recent }
    private readonly Assignments assignments = new();
    private readonly QuickSearchWidget search = new() { maxSearchTextLength = 160 };
    private readonly ScrollList roster = new(), details = new();
    private Page page;
    private SettingsTarget? target;

    internal bool Back()
    {
        if (confirmation != null) { confirmation = null; return true; }
        if (target != null || page != Page.Packs) { Navigate(Page.Packs); return true; }
        if (search.CurrentlyFocused()) { search.Unfocus(); return true; }
        if (!search.filter.Active) return false;
        search.Reset();
        Filter(assignments.Current with { Query = "" });
        return true;
    }

    private void Navigate(Page next, SettingsTarget? selection = null)
    {
        search.Unfocus();
        page = next;
        target = selection;
        layer = Layer.Target;
        observations = null;
        expanded = null;
        details.Reset();
    }

    internal SettingsCommand? Draw(Rect body, Rect mixer, SettingsSnapshot state, IUsSettingsQueries queries)
    {
        if (confirmation != null) return Confirm(body, state.Readable);
        var volume = Volume(mixer, state);
        float third = (body.width - 24f) / 3f;
        if (Tab(new Rect(4f, body.y, third, 32f), T("US.Panel.Packs"), page == Page.Packs && target == null))
            Navigate(Page.Packs);
        if (Tab(new Rect(12f + third, body.y, third, 32f),
            T("US.UI.Nav.Output") + " · " + FieldText.Value(state.Output.Mode), page == Page.Playback))
            Navigate(Page.Playback);
        if (Tab(new Rect(20f + third * 2f, body.y, third, 32f), T("US.Native.Why"), page == Page.Recent))
            Navigate(Page.Recent);
        body.yMin += 46f;
        if (page == Page.Playback) return Playback(body, state) ?? volume;
        if (page == Page.Recent) { Recent(body, state, queries); return volume; }
        if (target is { } selected) return Actions(body, state, queries, selected) ?? volume;
        return Packs(body, state) ?? volume;
    }

    private void Filter(Assignments.Filter next)
    {
        assignments.Change(next);
        roster.Reset();
    }

    private SettingsCommand? Packs(Rect area, SettingsSnapshot state)
    {
        var f = assignments.Current;
        float x = area.width - 400f;
        search.OnGUI(new Rect(0f, area.y + 3f, x - 14f, 28f));
        f = f with { Query = search.filter.Text };
        if (Tab(new Rect(x, area.y + 2f, 101f, 30f), T("US.B.ByObject"), !f.ByPack))
            f = f with { ByPack = false };
        if (Tab(new Rect(x + 109f, area.y + 2f, 117f, 30f), T("US.B.ByPack"), f.ByPack))
            f = f with { ByPack = true };
        bool only = f.SelectedOnly;
        Widgets.CheckboxLabeled(new Rect(x + 242f, area.y, 154f, 34f), T("US.Panel.SelectedOnly"), ref only);
        f = f with { SelectedOnly = only };
        if (f != assignments.Current) Filter(f);
        assignments.Update(state.Domains);
        search.noResultsMatched = assignments.Rows.Count == 0;
        area.yMin += 42f;

        if (state.Output.Mode is SettingsMode.Disabled or SettingsMode.Vanilla)
        {
            string note = T("US.Panel.Route." + state.Output.Mode);
            float w = state.Readable ? Math.Min(320f, area.width * .48f) : 0f;
            float h = Math.Max(46f, Text.CalcHeight(note, area.width - w - 12f));
            CenterLabel(new Rect(0f, area.y, area.width - w - 12f, h), note);
            if (state.Readable && Widgets.ButtonText(new Rect(area.width - w, area.y, w, h), T("US.Panel.UsePacks")))
                return new SetMode(SettingsMode.Fallback);
            area.yMin += h + 8f;
        }
        else if (state.Output.Volume == 0f) Note(ref area, T("US.Native.Muted"));
        else if (f.SelectedOnly && assignments.Rows.Count != 0) Note(ref area, T("US.Panel.Retained"));
        else if (assignments.Rows.Count != 0)
            Note(ref area, T(search.filter.Active || assignments.Rows.Any(r => r.Pack != null)
                ? "US.Panel.Assignments" : "US.Native.NoPacks"));

        if (assignments.Rows.Count == 0)
        {
            bool filtered = f.SelectedOnly || search.filter.Active || f.ByPack;
            Note(ref area, T(state.Domains.Count == 0 ? "US.Panel.NoTargets" : f.SelectedOnly
                ? "US.Panel.NoAssignments" : f.ByPack && !search.filter.Active ? "US.Native.NoPacks" : "US.Panel.NoMatches"));
            if (filtered && state.Domains.Count != 0 && Widgets.ButtonText(new Rect(0f, area.y, 220f, 34f), T("US.Panel.ClearFilters")))
            {
                search.Reset();
                Filter(new Assignments.Filter(""));
            }
            return null;
        }

        using var list = roster.Begin(area);
        PrepareRows(list.Width - 248f, state.Readable);
        SettingsCommand? change = null;
        foreach (var row in lines)
        {
            var rect = list.Take(row.Height);
            if (!list.Visible(rect)) continue;
            var (domain, pack) = row.Item;
            if (pack?.Selected == true) Widgets.DrawHighlightSelected(rect);
            else if (row.Shaded) Widgets.DrawLightHighlight(rect);
            var info = new Rect(10f, rect.y + 6f, list.Width - 248f, row.TitleHeight);
            Widgets.Label(info, row.Title);
            Secondary(new Rect(info.x, info.yMax, info.width, rect.yMax - info.yMax - 6f), row.Detail);
            TooltipHandler.TipRegion(new Rect(0f, rect.y, info.xMax, rect.height), row.Tip);

            if (pack != null)
            {
                bool value = pack.Selected;
                bool canChange = state.Readable && domain.Editable && pack.Available;
                var toggle = new Rect(rect.xMax - 222f, rect.center.y - 18f, 115f, 36f);
                if (canChange) Widgets.DrawHighlightIfMouseover(toggle);
                Widgets.CheckboxLabeled(toggle, T(value ? "US.Panel.Assigned" : "US.Panel.Assign"),
                    ref value, disabled: !canChange);
                if (canChange && value != pack.Selected) change = new SetPack(domain.Target, pack.Key, value);
            }
            if (domain.Editable && Widgets.ButtonText(new Rect(rect.xMax - 92f, rect.center.y - 17f, 84f, 34f), T("US.Panel.Actions")))
                Navigate(Page.Packs, domain.Target);
        }
        return change;
    }

    private sealed record Line(Assignments.Row Item, string Title, string Detail, string Tip,
        float TitleHeight, float Height, bool Shaded);
    private readonly List<Line> lines = new();
    private IReadOnlyList<Assignments.Row>? measured;
    private float measuredWidth;

    private void PrepareRows(float width, bool readable)
    {
        if (ReferenceEquals(measured, assignments.Rows) && measuredWidth == width) return;
        lines.Clear();
        // Names are usually enough. Disambiguate collisions on the row itself and keep the
        // exact target, source and key in the tooltip even when the search is by ID.
        var duplicates = assignments.Rows.GroupBy(r => (r.Domain.Label, r.Pack?.Label))
            .Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        foreach (var item in assignments.Rows)
        {
            var (d, p) = item;
            // An uninstalled race can have a shipped table but no action or pack to manage.
            // It remains searchable. Never hide a saved choice, including an orphan.
            if (p == null && readable && !d.Editable && !search.filter.Active) continue;
            string title = assignments.Current.ByPack ? p!.Label + "  →  " + d.Label
                : d.Label + "  →  " + (p?.Label ?? T("US.B.NoPack"));
            string kind = T("US.Panel.Kind." + d.Target.Kind);
            string identity = kind + " · " + FieldText.Id(d.Target);
            string status = !d.Editable ? d.Status : p == null ? T("US.B.NoPackHelp")
                : !p.Available ? T("US.Basic.Missing") : T(p.HasBoundSounds ? "US.Native.HasSounds" : "US.Panel.NoBoundEntries");
            string detail = status + "   ·   " + (duplicates.Contains((d.Label, p?.Label))
                ? identity + (p == null ? "" : "   /   " + p.Key) : kind);
            string tip = string.Join("\n", new[] { title, identity, p?.Key, p?.Author, p?.Source, d.Status }
                .Where(s => !string.IsNullOrWhiteSpace(s)));
            float h = Text.CalcHeight(title, width);
            lines.Add(new(item, title, detail, tip, h, h + Text.CalcHeight(detail, width) + 12f, lines.Count % 2 != 0));
        }
        measured = assignments.Rows;
        measuredWidth = width;
    }

    private static string T(string key) => key.Translate();

    private static bool Tab(Rect rect, string label, bool active)
    {
        Widgets.DrawOptionBackground(rect, active);
        return Widgets.ButtonText(rect, label, drawBackground: false, overrideTextAnchor: TextAnchor.MiddleCenter) && !active;
    }

    private static void CenterLabel(Rect rect, string label)
    {
        using var align = new TextBlock(TextAnchor.MiddleLeft);
        Widgets.Label(rect, label);
    }

    private static void Secondary(Rect rect, string text)
    {
        using var color = new TextBlock(ColoredText.SubtleGrayColor);
        Widgets.Label(rect, text);
    }

    private static void Note(ref Rect area, string text)
    {
        float h = Text.CalcHeight(text, area.width);
        Widgets.Label(new Rect(0f, area.y, area.width, h), text);
        area.yMin += h + 8f;
    }

    // Each page keeps its own viewport. Measure wrapped text at the actual content width;
    // the next GUI pass uses the completed list height for the native scrollbar.
    private sealed class ScrollList : IDisposable
    {
        private Vector2 offset;
        private float height, viewport, y;
        internal float Width { get; private set; }
        internal void Reset() { offset = default; height = 0f; }
        internal ScrollList Begin(Rect view)
        {
            Width = view.width - 20f;
            viewport = Math.Max(1f, view.height);
            y = 0f;
            Widgets.BeginScrollView(view, ref offset, new Rect(0f, 0f, Width, Math.Max(viewport - 1f, height)));
            return this;
        }
        internal Rect Take(float h)
        {
            var row = new Rect(0f, y, Width, h);
            y += h;
            return row;
        }
        internal bool Visible(Rect rect) => rect.yMax >= offset.y && rect.y <= offset.y + viewport;
        internal void Label(string text)
        {
            var row = Take(Text.CalcHeight(text, Width));
            if (Visible(row)) Widgets.Label(row, text);
            y += 6f;
        }
        public void Dispose()
        {
            height = y;
            Widgets.EndScrollView();
        }
    }
}
