using System;
using System.Collections.Generic;
using System.Linq;
using UniversalSqueaker.UI;
using UnityEngine;
using Verse;

namespace UniversalSqueaker;

internal sealed partial class NativeSettingsPage
{
    private void Filter(Assignments.Filter next)
    {
        assignments.Change(next);
        roster.Reset();
    }

    private SettingsCommand? Packs(Rect area, SettingsSnapshot state)
    {
        var f = assignments.Current;
        bool wrap = area.width < 730f;
        float x = area.width - (wrap ? 386f : 564f);
        var field = new Rect(0f, area.y + 2f, x - 16f, 30f);
        search.OnGUI(field);
        if (!search.filter.Active && !search.CurrentlyFocused())
        {
            using var hint = new TextBlock(TextAnchor.MiddleLeft, Muted);
            Widgets.LabelEllipses(new Rect(field.x + 34f, field.y, field.width - 42f, field.height), T("US.Native.SearchHint"));
        }
        TooltipHandler.TipRegion(field, T("US.Native.SearchHint"));
        f = f with { Query = search.filter.Text };
        if (Option(new Rect(x, area.y + 1f, 100f, 32f), T("US.B.ByObject"), !f.ByPack))
            f = f with { ByPack = false };
        if (Option(new Rect(x + 100f, area.y + 1f, 126f, 32f), T("US.Native.ByPack"), f.ByPack))
            f = f with { ByPack = true };
        var only = new Rect(x + 244f, area.y, 142f, 34f);
        bool selected = Check(only, T("US.Panel.SelectedOnly"), f.SelectedOnly);
        if (selected != f.SelectedOnly) f = f.OnlyAssigned(selected);
        var include = new Rect(wrap ? 0f : only.xMax, area.y + (wrap ? 38f : 0f), 178f, 34f);
        bool packless = Check(include, T("US.Panel.ShowPackless"), f.IncludePackless, f.CanShowPackless);
        if (packless != f.IncludePackless) f = f.WithPackless(packless);
        if (f != assignments.Current) Filter(f);
        assignments.Update(state);
        var columns = new Columns(roster.ContentWidth(area.width), f.ByPack);
        PrepareRows(columns);
        search.noResultsMatched = lines.Count == 0;
        area.yMin += wrap ? 86f : 48f;

        if (state.Output.Mode is SettingsMode.Disabled or SettingsMode.Vanilla)
        {
            string note = T("US.Panel.Route." + state.Output.Mode);
            float w = state.Readable ? Math.Min(300f, area.width * .45f) : 0f;
            float h = Math.Max(38f, Text.CalcHeight(note, area.width - w - 12f));
            CenterLabel(new Rect(0f, area.y, area.width - w - 12f, h), note, Gold);
            if (state.Readable && Widgets.ButtonText(new Rect(area.width - w, area.y, w, h), T("US.Panel.UsePacks")))
                return new SetMode(SettingsMode.Fallback);
            area.yMin += h + 8f;
        }
        if (state.Output.Volume == 0f) Note(ref area, T("US.Native.Muted"), Gold);

        if (lines.Count == 0)
        {
            bool filtered = search.filter.Active || f.SelectedOnly || f.ByPack;
            string title = !filtered || (f.ByPack && !f.SelectedOnly && !search.filter.Active)
                ? T("US.Native.NoPack") : T(f.SelectedOnly ? "US.Panel.NoAssignments" : "US.Panel.NoMatches");
            string help = filtered ? "" : T("US.Native.NoPacks");
            if (Empty(area, title, help, filtered ? TexButton.Search : microphone, filtered ? T("US.Panel.ClearFilters") : null))
            {
                search.Reset();
                Filter(new Assignments.Filter(""));
            }
            return null;
        }
        if (f.SelectedOnly) Note(ref area, T("US.Panel.Retained"));
        else if (assignments.PairCount == 0 && !search.filter.Active) Note(ref area, T("US.Native.NoPacks"));

        var header = new Rect(0f, area.y, columns.Width, 34f);
        Widgets.DrawBoxSolid(header, Recess);
        CenterLabel(columns.Target(header), T("US.Native.Target"), Muted);
        CenterLabel(columns.Pack(header), T("US.Native.Pack"), Muted);
        if (assignments.PairCount != 0)
        {
            using var align = new TextBlock(TextAnchor.MiddleRight, assignments.AssignedCount > 0 ? Gold : Muted);
            Widgets.Label(new Rect(header.xMax - 220f, header.y, 208f, header.height),
                "US.Native.AssignedCount".Translate(assignments.AssignedCount, assignments.PairCount));
        }
        area.yMin = header.yMax;
        using var list = roster.Begin(area);
        SettingsCommand? change = null;
        foreach (var row in lines)
        {
            var rect = list.Take(row.Height);
            if (!list.Visible(rect)) continue;
            var pack = row.Item.Pack;
            bool assigned = pack?.Selected == true;
            bool hasAudio = pack is { Available: true, HasBoundSounds: true };
            var ink = hasAudio ? ColoredText.ExpectationsColor : Gold;
            if (assigned)
            {
                Widgets.DrawBoxSolid(rect, hasAudio ? new Color(0.4f, 0.82f, 0.66f, .08f) : Chosen);
                Widgets.DrawBoxSolid(new Rect(0f, rect.y, 3f, rect.height), ink);
            }
            else if (row.Shaded) Widgets.DrawLightHighlight(rect);
            Widgets.DrawHighlightIfMouseover(rect);
            Widgets.DrawLineHorizontal(0f, rect.yMax - 1f, rect.width, Rule);

            var targetCell = columns.Target(rect);
            if (row.Item.Nested)
            {
                Widgets.DrawBoxSolid(new Rect(targetCell.x, rect.y, 2f, rect.height), Rule);
                targetCell.xMin += Indent;
            }
            if (row.Item.Fold is { } fold)
            {
                targetCell.yMax -= FoldSpace;
                var button = new Rect(targetCell.x + Columns.IconSpace, targetCell.yMax - 4f,
                    Math.Min(130f, targetCell.width - Columns.IconSpace), 32f);
                if (Option(button, fold.Caption)) assignments.Toggle(fold);
            }
            var well = new Rect(targetCell.x - 3f, targetCell.center.y - 19f, 38f, 38f);
            Widgets.DrawBoxSolid(well, Recess);
            Widgets.DrawTextureFitted(well, row.Icon, .87f);
            targetCell.xMin += Columns.IconSpace;
            row.Target.Draw(targetCell);
            row.Pack.Draw(columns.Pack(rect), assigned ? ink : null);
            if (pack != null) Link(columns.LinkX, rect.center.y, assigned ? ink : new Color32(113, 129, 136, 255));
            TooltipHandler.TipRegion(new Rect(0f, rect.y, rect.width - Columns.Controls, rect.height), row.Tip);

            if (row.Item.Domain is not { } domain) continue;
            if (pack != null)
            {
                var toggle = new Rect(rect.xMax - 222f, rect.center.y - 17f, 118f, 34f);
                if (Assignment(toggle, assigned, state.Readable && domain.Editable && pack.Available))
                    change = new SetPack(domain.Target, pack.Key, !assigned);
            }
            if (domain.Editable && Option(new Rect(rect.xMax - 96f, rect.center.y - 17f, 86f, 34f), T("US.Panel.Actions")))
                Navigate(Page.Packs, domain.Target);
        }
        return change;
    }

    // Resolve artwork only for this window. A missing icon has no bearing on eligibility.
    private readonly PawnIcons pawnIcons = new();
    private Texture2D Thumbnail(SettingsTarget target)
    {
        if (target.Kind == SettingsKind.WorldObject) return TexButton.ShowOtherFactionBases;
        if (target.Kind == SettingsKind.Pawn) return pawnIcons.Get(target);
        var icon = DefDatabase<ThingDef>.GetNamedSilentFail(target.DefName)?.uiIcon;
        return icon != null && icon != BaseContent.BadTex ? icon : TexButton.CategorizedResourceReadout;
    }

    private static bool Assignment(Rect rect, bool assigned, bool editable)
    {
        if (editable)
            return assigned ? Option(rect, T("US.Native.Unassign")) : Widgets.ButtonText(rect, T("US.Panel.Assign"));
        using var align = new TextBlock(TextAnchor.MiddleCenter, Muted);
        Widgets.Label(rect, T(assigned ? "US.Panel.Assigned" : "US.Native.Unassigned"));
        return false;
    }

    // A static link indicates only the current choice, never a sample, meter or playback.
    private static readonly int[] bars = [4, 10, 18, 8, 24, 14, 6];
    private static void Link(float x, float y, Color ink)
    {
        if (Event.current.type != EventType.Repaint) return;
        Widgets.DrawLineHorizontal(x - 30f, y, 12f, ink);
        Widgets.DrawLineHorizontal(x + 18f, y, 12f, ink);
        for (int i = 0; i < bars.Length; i++)
            Widgets.DrawBoxSolid(new Rect(x - 13f + 4f * i, y - bars[i] / 2f, 2f, bars[i]), ink);
    }

    // Headers, wrapping and hit regions all use the same two columns in either order.
    private readonly record struct Columns(float Width, bool ByPack)
    {
        internal const float IconSpace = 44f, Controls = 234f;
        private const float Gap = 84f, Inset = 14f;
        internal float TargetWidth => MathF.Round((Width - Inset - Controls - Gap) * .46f);
        internal float PackWidth => Width - Inset - Controls - Gap - TargetWidth;
        internal float LinkX => Inset + (ByPack ? PackWidth : TargetWidth) + Gap / 2f;
        internal Rect Target(Rect row) => new(ByPack ? LinkX + Gap / 2f : Inset, row.y, TargetWidth, row.height);
        internal Rect Pack(Rect row) => new(ByPack ? Inset : LinkX + Gap / 2f, row.y, PackWidth, row.height);
    }

    private sealed class Cell(string title, string detail, float width, bool checkedPack = false)
    {
        private const float CheckSpace = 22f;
        private readonly float titleHeight = Text.CalcHeight(title, width);
        private readonly float detailHeight = Text.CalcHeight(detail, checkedPack ? width - CheckSpace : width);
        internal float Height => titleHeight + 2f + detailHeight;
        internal void Draw(Rect rect, Color? color = null)
        {
            float y = rect.center.y - Height / 2f;
            Widgets.Label(new Rect(rect.x, y, rect.width, titleHeight), title);
            var sub = new Rect(rect.x, y + titleHeight + 2f, rect.width, detailHeight);
            if (checkedPack)
            {
                Widgets.CheckboxDraw(sub.x, sub.y + 2f, true, false, 16f);
                sub.xMin += CheckSpace;
            }
            using var tint = new TextBlock(color ?? Muted);
            Widgets.Label(sub, detail);
        }
    }

    private const float Indent = 22f, FoldSpace = 36f;
    private sealed record Line(Assignments.Row Item, Texture2D Icon, Cell Target, Cell Pack, string Tip, bool Shaded)
    {
        internal float Height => Math.Max(70f, Math.Max(Target.Height + (Item.Fold.HasValue ? FoldSpace : 0f), Pack.Height) + 18f);
    }
    private readonly List<Line> lines = new();
    private IReadOnlyList<Assignments.Group>? measured;
    private Columns measuredColumns;

    private void PrepareRows(Columns columns)
    {
        if (ReferenceEquals(measured, assignments.Groups) && measuredColumns == columns) return;
        lines.Clear();
        foreach (var item in assignments.Groups.SelectMany(g => g.Visible))
        {
            var p = item.Pack;
            float width = columns.TargetWidth - Columns.IconSpace - (item.Nested ? Indent : 0f);
            if (item.Domain is not { } d)
            {
                AddDefinition(item, item.Definition!, columns, width);
                continue;
            }
            bool duplicate = assignments.Duplicate(d, p);
            string kind = item.Kind;
            string identity = kind + " · " + FieldText.Id(d.Target);
            string status = !d.Editable ? d.Status : p == null ? T("US.B.NoPackHelp")
                : !p.Available ? T("US.Basic.Missing") : T(p.HasBoundSounds ? "US.Native.HasSounds" : "US.Panel.NoBoundEntries");
            bool assigned = d.Editable && p is { Selected: true, Available: true };
            if (assigned) status = T("US.Panel.Assigned") + " · " + status;
            if (duplicate && p != null) status += " · " + p.Key;
            var targetCell = new Cell(item.Label, duplicate ? identity : kind, width);
            var packCell = new Cell(p?.Label ?? T("US.Native.NoPack"), status, columns.PackWidth, assigned);
            string tip = string.Join("\n", new[] { d.Label, identity, p?.Label, p?.Key, p?.Author, p?.Source, d.Status }
                .Where(s => !string.IsNullOrWhiteSpace(s)));
            lines.Add(new(item, Thumbnail(d.Target), targetCell, packCell, tip, lines.Count % 2 != 0));
        }
        measured = assignments.Groups;
        measuredColumns = columns;
    }

    private void AddDefinition(Assignments.Row item, SettingsDefinition d, Columns columns, float width)
    {
        var target = new Cell(item.Label, item.Identity, width);
        var pack = new Cell(T("US.Native.NoPack"), item.Source, columns.PackWidth);
        string tip = string.Join("\n", item.Label, item.Identity, item.Source, d.PackageId, item.Baseline?.PackageId).Trim();
        lines.Add(new(item, pawnIcons.Get(d.DefName, d.IsXenotype), target, pack, tip, lines.Count % 2 != 0));
    }
}
