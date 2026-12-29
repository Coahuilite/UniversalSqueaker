using System;
using System.Collections.Generic;
using RimWorld;
using UniversalSqueaker.UI;
using UnityEngine;
using Verse;

namespace UniversalSqueaker;

// Presentation only. The window submits at most one explicit edit and reads the result back.
// Neither the search nor the current action target is a saved preference.
internal sealed partial class NativeSettingsPage
{
    private readonly SettingsWindowOwner owner;
    internal NativeSettingsPage(SettingsWindowOwner owner)
    {
        this.owner = owner;
        // After a handoff, return to the native control that shows the resolved value.
        if (owner.Numbers.Draft?.Original is SetActivity or SetDistanceRange) page = Page.Playback;
    }
    private enum Page { Packs, Playback, Recent }
    private readonly Assignments assignments = new();
    private readonly QuickSearchWidget search = new() { maxSearchTextLength = 160 };
    private readonly QuickSearchWidget recentSearch = new() { maxSearchTextLength = 160 };
    private readonly ScrollList roster = new();
    private readonly Dictionary<(Page, SettingsTarget?, Layer), ScrollList> viewports = new();
    private ScrollList Details
    {
        get
        {
            var key = (page, target, layer);
            if (!viewports.TryGetValue(key, out var view)) viewports.Add(key, view = new ScrollList());
            return view;
        }
    }
    // Changing the game language unloads textures. Reacquire the mod icon for each window.
    private readonly Texture2D? microphone = ContentFinder<Texture2D>.Get("UI/Icons/USMicrophoneLarge", false);
    private readonly List<TabRecord> tabs = new()
    {
        new(T("US.Native.Packs"), null, true),
        new("", null, false),
        new(T("US.Native.Why"), null, false)
    };
    private Page page;
    private SettingsTarget? target;
    internal string SaveHint => T(page == Page.Packs && target == null ? "US.Panel.Basic" : "US.Native.Autosave");

    internal bool CancelConfirmation()
    {
        if (confirmation == null) return false;
        confirmation = null;
        return true;
    }

    internal bool Back()
    {
        if (target != null)
        {
            if (actionSearch.CurrentlyFocused()) { actionSearch.Unfocus(); return true; }
            if (actionSearch.filter.Active) { actionSearch.Reset(); Details.Reset(); return true; }
            if (choosingSource) { choosingSource = false; return true; }
        }
        if (page == Page.Recent)
        {
            if (recentSearch.CurrentlyFocused()) { recentSearch.Unfocus(); return true; }
            if (recentSearch.filter.Active) { ClearRecentSearch(); return true; }
        }
        if (target != null || page != Page.Packs) { Navigate(Page.Packs); return true; }
        if (search.CurrentlyFocused()) { search.Unfocus(); return true; }
        if (!search.filter.Active) return false;
        search.Reset();
        Filter(assignments.Current with { Query = "" });
        return true;
    }

    private void Navigate(Page next, SettingsTarget? selection = null)
    {
        if (!owner.ResolveDraft()) return;
        search.Unfocus();
        recentSearch.Unfocus();
        actionSearch.Unfocus();
        actionSearch.Reset();
        allActions = false;
        expandedGroups.Clear();
        grouped = null;
        page = next;
        target = selection;
        layer = Layer.Target;
        choosingSource = false;
        if (selection != null) Details.Reset();
        observations = null;
        expanded = null;
    }

    internal SettingsCommand? Draw(Rect body, Rect mixer, SettingsSnapshot state, IUsRuntimeQueries queries)
    {
        if (confirmation != null)
        {
            if (owner.ResolveDraft()) return Confirm(body, state.Readable);
            confirmation = null;
            return null;
        }
        var volume = Volume(mixer, state);
        body.yMin += TabDrawer.TabHeight;
        Widgets.DrawMenuSection(body);
        tabs[(int)Page.Playback].label = T("US.UI.Nav.Output") + " · " + FieldText.Value(state.Output.Enabled);
        for (int i = 0; i < tabs.Count; i++)
        {
            tabs[i].selected = i == (int)page;
            tabs[i].labelColor = tabs[i].selected ? Gold : Color.white;
        }
        var tab = TabDrawer.DrawTabs(body, tabs, body.width);
        if (tab != null && (!tab.Selected || target != null)) Navigate((Page)tabs.IndexOf(tab));

        var content = body.ContractedBy(12f);
        Widgets.BeginGroup(content);
        try
        {
            var area = content.AtZero();
            if (page == Page.Playback) return Playback(area, state) ?? volume;
            if (page == Page.Recent) { Recent(area, state, queries); return volume; }
            if (target is { } selected) return Actions(area, state, queries, selected) ?? volume;
            return Packs(area, state, queries) ?? volume;
        }
        finally { Widgets.EndGroup(); }
    }

    private static readonly Color Gold = new Color32(242, 208, 145, 255);
    private static readonly Color Muted = new Color32(179, 190, 195, 255);
    private static readonly Color Rule = new Color32(139, 159, 172, 72);
    private static readonly Color Recess = new Color32(7, 10, 12, 92);
    private static readonly Color Chosen = new Color32(206, 156, 80, 38);

    private static string T(string key) => key.Translate();

    internal void Heading(Rect rect, OutputStatus status)
    {
        if (microphone != null)
        {
            using var tint = new TextBlock(Gold);
            Widgets.DrawTextureFitted(new Rect(-7f, rect.center.y - 25f, 50f, 50f), microphone, 1f);
            rect.xMin += 44f;
        }
        string badge = FieldText.OutputLabel(status);
        if (badge.Length != 0)
        {
            rect.height = 30f;
            CenterLabel(new Rect(rect.x, rect.yMax, rect.width, 22f), badge, Gold);
        }
        string version = "v" + AboutWindow.ModVersion;
        float width = Text.CalcSize(version).x + 22f;
        string title = T("US.SettingsCategory");
        float left;
        using (new TextBlock(GameFont.Medium, TextAnchor.MiddleLeft))
        {
            rect.width = Math.Max(0f, rect.width - width - 18f);
            float measured = Text.CalcSize(title).x;
            if (measured <= rect.width) Widgets.Label(rect, title);
            else Widgets.LabelEllipses(rect, title);
            left = rect.x + Math.Min(measured, rect.width) + 8f;
        }
        var link = new Rect(left, rect.center.y - 14f, width, 28f);
        bool hover = Mouse.IsOver(link);
        Widgets.DrawBoxSolidWithOutline(link, hover ? Chosen : Recess, hover ? Gold : Rule);
        TooltipHandler.TipRegion(link, T("US.About.Title"));
        if (Widgets.ButtonText(link, version, drawBackground: false, doMouseoverSound: true, textColor: hover ? Gold : Muted,
                overrideTextAnchor: TextAnchor.MiddleCenter)) owner.ShowAbout();
    }

    private static void SearchBox(QuickSearchWidget widget, Rect field, string hintKey)
    {
        widget.OnGUI(field);
        if (!widget.filter.Active && !widget.CurrentlyFocused())
        {
            using var hint = new TextBlock(TextAnchor.MiddleLeft, Muted);
            Widgets.LabelEllipses(new Rect(field.x + 34f, field.y, field.width - 42f, field.height), T(hintKey));
        }
        TooltipHandler.TipRegion(field, T(hintKey));
    }

    private static bool Option(Rect rect, string label, bool active = false)
    {
        bool hover = Mouse.IsOver(rect);
        Widgets.DrawBoxSolidWithOutline(rect, active ? Chosen : Recess, active || hover ? Gold : Rule);
        if (hover) Widgets.DrawHighlight(rect);
        return Widgets.ButtonText(rect, label, drawBackground: false, doMouseoverSound: !active,
            textColor: active ? Gold : Color.white, overrideTextAnchor: TextAnchor.MiddleCenter) && !active;
    }

    // An empty box is a neutral choice, not an error. Keep Verse's click and sound handling.
    private static bool Check(Rect rect, string label, bool value, bool enabled = true)
    {
        if (enabled) Widgets.DrawHighlightIfMouseover(rect);
        float y = rect.center.y - 10f;
        if (value) Widgets.CheckboxDraw(rect.x + 6f, y, true, !enabled, 20f);
        else Widgets.DrawBoxSolidWithOutline(new Rect(rect.x + 8f, y + 2f, 16f, 16f), Recess, Muted);
        var caption = new Rect(rect.x + 34f, rect.y, rect.width - 34f, rect.height);
        using (new TextBlock(TextAnchor.MiddleLeft, !enabled ? Muted : value ? Gold : Color.white))
            Widgets.LabelEllipses(caption, label);
        if (Mouse.IsOver(rect) && Text.CalcSize(label).x > caption.width)
            TooltipHandler.TipRegion(rect, label);
        if (enabled) Widgets.ToggleInvisibleDraggable(rect, ref value, doMouseoverSound: true);
        return value;
    }

    private static void CenterLabel(Rect rect, string label, Color? color = null)
    {
        using var align = new TextBlock(TextAnchor.MiddleLeft, color ?? Color.white);
        Widgets.Label(rect, label);
    }

    private static void Secondary(Rect rect, string text)
    {
        using var color = new TextBlock(Muted);
        Widgets.Label(rect, text);
    }

    private static void Note(ref Rect area, string text, Color? color = null)
    {
        float h = Text.CalcHeight(text, area.width);
        using var tint = new TextBlock(color ?? Muted);
        Widgets.Label(new Rect(0f, area.y, area.width, h), text);
        area.yMin += h + 8f;
    }

    private static bool Empty(Rect area, string title, string help, Texture2D? icon, string? action = null)
    {
        float titleHeight;
        using (new TextBlock(GameFont.Medium)) titleHeight = Text.CalcHeight(title, area.width);
        float helpHeight = help.Length == 0 ? 0f : Text.CalcHeight(help, area.width) + 6f;
        float height = titleHeight + helpHeight + (action == null ? 0f : 52f);
        float y = area.y + Math.Max(0f, (area.height - height) / 2f);
        if (icon != null && y - area.y >= 72f)
        {
            using var tint = new TextBlock(Gold);
            Widgets.DrawTextureFitted(new Rect(area.center.x - 32f, y - 70f, 64f, 64f), icon, action == null ? 1f : .5f);
        }
        using (new TextBlock(GameFont.Medium, TextAnchor.MiddleCenter))
            Widgets.Label(new Rect(0f, y, area.width, titleHeight), title);
        y += titleHeight;
        if (helpHeight > 0f)
        {
            using var hint = new TextBlock(TextAnchor.MiddleCenter, Muted);
            Widgets.Label(new Rect(0f, y + 6f, area.width, helpHeight - 6f), help);
            y += helpHeight;
        }
        return action != null && Widgets.ButtonText(new Rect(area.center.x - 105f, y + 16f, 210f, 36f), action);
    }

    // Each page keeps its own viewport. Measure wrapped text at the actual content width;
    // the next GUI pass uses the completed list height for the native scrollbar.
    private sealed class ScrollList : IDisposable
    {
        private Vector2 offset;
        private float height, viewport, y;
        internal float Width { get; private set; }
        internal float ContentWidth(float width) => height > viewport ? width - 20f : width;
        internal void Reset() { offset = default; height = 0f; }
        internal ScrollList Begin(Rect view)
        {
            Width = ContentWidth(view.width);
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
        internal void Section(string title)
        {
            var row = Take(32f);
            CenterLabel(row, title, Gold);
            float start = Text.CalcSize(title).x + 12f;
            if (start < Width) Widgets.DrawLineHorizontal(start, row.center.y, Width - start, Rule);
        }
        internal void Label(string text, Color? color = null, float indent = 0f)
        {
            using var tint = new TextBlock(color ?? Color.white);
            var row = Take(Text.CalcHeight(text, Width - indent));
            row.xMin += indent;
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
