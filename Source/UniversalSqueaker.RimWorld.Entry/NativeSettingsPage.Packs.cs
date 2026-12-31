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

    private SettingsCommand? Packs(Rect area, SettingsSnapshot state, IUsRuntimeQueries queries)
    {
        var f = assignments.Current;
        float x = area.width - 408f;
        var field = new Rect(0f, area.y + 2f, x - 16f, 30f);
        SearchBox(search, field, "US.Native.SearchHint");
        f = f with { Query = search.filter.Text };
        if (Option(new Rect(x, area.y + 1f, 100f, 32f), T("US.B.ByObject"), !f.ByPack))
            f = f with { ByPack = false };
        if (Option(new Rect(x + 100f, area.y + 1f, 126f, 32f), T("US.Native.ByPack"), f.ByPack))
            f = f with { ByPack = true };
        if (Option(new Rect(x + 240f, area.y + 1f, 132f, 32f), f.KindLabel)) f = f.NextKind();
        if (f.Kind.HasValue && Option(new Rect(x + 374f, area.y + 1f, 34f, 32f), "×")) f = f with { Kind = null };
        assignments.Update(state);
        // The last filter needs room for its clear button even when the label is disabled.
        Rect Facet(float start, float end) => new(area.width * start, area.y + 38f, area.width * (end - start), 32f);
        if (Check(Facet(0f, .15f), T("US.Panel.Assigned"), f.Assigned == true) != (f.Assigned == true))
            f = f.ToggleStatus(true);
        if (Check(Facet(.15f, .32f), T("US.Native.Unassigned"), f.Assigned == false) != (f.Assigned == false))
            f = f.ToggleStatus(false);
        if (Check(Facet(.32f, .52f), assignments.MissingLabel, f.Missing) != f.Missing)
            f = f.ToggleIssue(Assignments.Issue.MissingPack);
        if (Check(Facet(.52f, .76f), assignments.UnloadedLabel, f.Unloaded) != f.Unloaded)
            f = f.ToggleIssue(Assignments.Issue.UnloadedTarget);
        // The check describes the visible rows. A separate × clears a saved
        // preference even when the current view cannot show packless objects.
        var packless = Facet(.76f, 1f);
        if (f.ShowPackless.HasValue)
        {
            packless.xMax -= 36f;
            if (Option(new Rect(packless.xMax, packless.y, 34f, packless.height), "×"))
                f = f with { ShowPackless = null };
        }
        bool include = Check(packless, T("US.Panel.ShowPackless"), f.IncludePackless, f.CanShowPackless);
        if (include != f.IncludePackless)
            f = f with { ShowPackless = include == f.Searching ? null : include };
        if (f != assignments.Current)
        {
            Filter(f);
            assignments.Update(state);
        }
        var columns = new Columns(roster.ContentWidth(area.width), f.ByPack);
        PrepareRows();
        search.noResultsMatched = lines.Count == 0;
        area.yMin += 78f;

        if (!state.Output.Enabled)
        {
            string note = T("US.Panel.Route.Disabled");
            float w = state.Readable ? Math.Min(300f, area.width * .45f) : 0f;
            float h = Math.Max(38f, Text.CalcHeight(note, area.width - w - 12f));
            CenterLabel(new Rect(0f, area.y, area.width - w - 12f, h), note, Gold);
            if (state.Readable && Widgets.ButtonText(new Rect(area.width - w, area.y, w, h), T("US.Panel.UsePacks")))
                return new SetSwitch(SettingsSwitch.Enabled, true);
            area.yMin += h + 8f;
        }
        if (state.Output.Status.Muted) Note(ref area, T("US.Native.Muted"), Gold);

        if (lines.Count == 0)
        {
            bool filtered = f.Searching || f.Narrowed;
            string title = T(filtered ? "US.Panel.NoMatches" : "US.Native.NoPack");
            string help = filtered ? "" : T("US.Native.NoPacks");
            // An editable child can retain tuning after its last pack is removed.
            bool browse = !filtered && state.Domains.Any(d => d.Editable && d.Packs.Count == 0);
            string? action = browse ? T("US.Panel.ShowPackless")
                : filtered || f.ByPack ? T("US.Panel.ClearFilters") : null;
            if (browse) help += "\n" + T("US.Native.PacklessActions");
            if (Empty(area, title, help, filtered ? TexButton.Search : microphone, action))
            {
                search.Reset();
                Filter(new Assignments.Filter("", ShowPackless: browse ? true : null));
            }
            return null;
        }

        if (state.Readable && state.Output.Enabled && !state.Output.Status.Muted
            && !state.PublicationPending && state.Save != SettingsSave.Failed)
        {
            if (showNextStep) Note(ref area, T("US.Native.AfterAssign"));
            else if (guide != PackGuide.None)
                Note(ref area, T(guide == PackGuide.Assign ? "US.Native.AssignHint" : "US.Native.ReplaceHint"), Gold);
        }

        var header = new Rect(0f, area.y, columns.Width, 32f);
        Widgets.DrawBoxSolid(header, Recess);
        CenterLabel(columns.Target(header), T("US.Native.Target"), Muted);
        CenterLabel(columns.Pack(header), T("US.Native.Pack"), Muted);
        using (new TextBlock(TextAnchor.MiddleRight, assignments.AssignedCount > 0 ? Gold : Muted))
            Widgets.Label(new Rect(header.xMax - 232f, header.y, 222f, header.height), assignments.Summary);
        if (f.Assigned.HasValue) TooltipHandler.TipRegion(header, T("US.Panel.Retained"));
        area.yMin = header.yMax;
        using var list = roster.Begin(area);
        SettingsCommand? change = null;
        foreach (var line in lines)
        {
            var item = line.Item;
            var rect = list.Take(line.Height);
            if (!list.Visible(rect)) continue;
            var pack = item.Pack;
            string query = item.MatchNote.Length == 0 ? "" : f.Query.Trim();
            bool assigned = pack?.Selected == true;
            var ink = pack is { Available: true, HasBoundSounds: true } ? ColoredText.ExpectationsColor : Gold;
            if (assigned)
            {
                Widgets.DrawBoxSolid(rect, pack!.Available ? new Color(0.4f, 0.82f, 0.66f, .08f) : Chosen);
                Widgets.DrawBoxSolid(new Rect(0f, rect.y, 3f, rect.height), ink);
            }
            else if (line.Shaded) Widgets.DrawLightHighlight(rect);
            Widgets.DrawHighlightIfMouseover(rect);
            if (!item.Continuation) Widgets.DrawLineHorizontal(0f, rect.y, rect.width, Rule);

            var targetCell = columns.Target(rect);
            if (item.Nested)
            {
                Widgets.DrawBoxSolid(new Rect(targetCell.x, rect.y, 2f, rect.height), Rule);
                targetCell.xMin += 20f;
            }
            if (item.Fold is { } fold)
            {
                var button = new Rect(targetCell.x + 42f, targetCell.yMax - 36f, 134f, 32f);
                if (Option(button, fold.Caption)) assignments.Toggle(fold);
                targetCell.yMax -= 34f;
            }
            if (!item.Continuation)
            {
                var well = new Rect(targetCell.x - 3f, targetCell.center.y - 19f, 38f, 38f);
                Widgets.DrawBoxSolid(well, Recess);
                Widgets.DrawTextureFitted(well, line.Icon, .87f);
                targetCell.xMin += 42f;
                if (item.Domain is { Editable: true } domain && !item.Recovery)
                {
                    if (Option(new Rect(targetCell.xMax - 78f, targetCell.center.y - 16f, 78f, 32f), T("US.Panel.Actions")))
                        Navigate(Page.Packs, domain.Target);
                    targetCell.xMax -= 84f;
                }
                string label = item.Label, identity = line.Identity;
                if (!item.PackMatch && query.Length > 0)
                {
                    label = FieldText.Excerpt(label, (int)targetCell.width, query);
                    if (!label.Contains(query, StringComparison.OrdinalIgnoreCase))
                        identity = FieldText.Excerpt(identity.Contains(query, StringComparison.OrdinalIgnoreCase)
                            ? identity : item.MatchNote, (int)targetCell.width, query);
                }
                Cell(targetCell, label, identity);
            }
            else Widgets.DrawBoxSolid(new Rect(targetCell.x + 14f, rect.y, 2f, rect.height), Rule);

            var packCell = columns.Pack(rect);
            var action = new Rect(rect.xMax - 132f, rect.center.y - 17f, 122f, 34f);
            TooltipHandler.TipRegion(new Rect(0f, rect.y, rect.width - Columns.Controls, rect.height), line.Tip);
            if (item.Recovery)
            {
                CenterLabel(packCell, T("US.Panel.Removed"), Gold);
                if (Option(action, T("US.Panel.Replacements"))) Filter(f with { ByPack = false });
                continue;
            }

            if (pack == null)
            {
                Cell(packCell, item.Status, line.Detail);
                continue;
            }
            if (state.Readable && item.Domain is { Editable: true } editable && pack.Available &&
                !item.CanRemove && pack.Recommendation is { } source)
            {
                var review = new Rect(columns.LinkX - 35f, rect.center.y - 16f, 70f, 32f);
                if (Option(review, T("US.Native.ReviewTuning")))
                {
                    var behavior = queries.Behavior(editable.Target);
                    var offer = behavior.Sources.FirstOrDefault(s => s.Key == source);
                    if (!behavior.CanChangeSource || offer == null || behavior.SourceId == source)
                        Navigate(Page.Packs, editable.Target);
                    else ConfirmSource(editable.Target, behavior, offer, pack);
                }
            }
            else Link(columns.LinkX, rect.center.y, assigned ? ink : new Color32(113, 129, 136, 255));
            if (item.CanRemove)
            {
                var tag = new Rect(packCell.x, packCell.y, 82f, packCell.height);
                CenterLabel(tag, item.Status, Gold);
                packCell.xMin = tag.xMax;
                string summary = line.Summary;
                if (item.PackMatch)
                    summary = FieldText.Excerpt(summary.Contains(query, StringComparison.OrdinalIgnoreCase)
                        ? summary : pack.Key, (int)packCell.width, query);
                Cell(packCell, summary, "");
                if (state.Readable && Option(action, T("US.Panel.Remove") + "…"))
                    confirmation = new(T("US.Panel.RemoveTitle"), item.Confirmation,
                        T("US.Panel.Remove"), item.Removal);
            }
            else
            {
                string summary = line.Summary, detail = line.Detail;
                if (item.PackMatch)
                {
                    summary = FieldText.Excerpt(summary, (int)packCell.width, query);
                    if (!summary.Contains(query, StringComparison.OrdinalIgnoreCase))
                    {
                        string prefix = detail + " · ";
                        detail = prefix + FieldText.Excerpt(item.MatchNote,
                            (int)(packCell.width - Text.CalcSize(prefix).x), query);
                    }
                }
                Cell(packCell, summary, detail, assigned ? ink : Muted);
                if (Assignment(action, pack, state.Readable && item.Domain!.Editable))
                {
                    change = new SetPack(item.Domain!.Target, pack.Key, !assigned);
                    lastAssignment = assigned ? null : (item.Domain.Target, pack.Key);
                }
            }
        }
        return change;
    }

    internal void Removed(RemoveMissingPack command, SettingsSnapshot after) => assignments.Removed(command, after);

    // Resolve artwork only for this window. A missing icon has no bearing on eligibility.
    private readonly PawnIcons pawnIcons = new();
    private Texture2D Thumbnail(SettingsTarget target)
    {
        if (target.Kind == SettingsKind.WorldObject) return TexButton.ShowOtherFactionBases;
        if (target.Kind == SettingsKind.Pawn) return pawnIcons.Get(target);
        var icon = DefDatabase<ThingDef>.GetNamedSilentFail(target.DefName)?.uiIcon;
        return icon != null && icon != BaseContent.BadTex ? icon : TexButton.CategorizedResourceReadout;
    }

    private static bool Assignment(Rect rect, SettingsPack pack, bool editable)
    {
        if (pack.Available && editable)
            return pack.Selected ? Option(rect, T("US.Native.Unassign")) : Widgets.ButtonText(rect, T("US.Panel.Assign"));
        using var align = new TextBlock(TextAnchor.MiddleCenter, Muted);
        Widgets.Label(rect, T(!pack.Available && pack.Selected ? "US.Native.Retained"
            : pack.Selected ? "US.Panel.Assigned" : "US.Native.Unassigned"));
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

    // Keep long identifiers inside their own cell. The tooltip carries the full
    // pair, including target kind and child, independently of column order.
    private readonly record struct Columns(float Width, bool ByPack)
    {
        internal const float Controls = 144f;
        private const float Gap = 76f, Inset = 14f;
        private float TargetWidth => MathF.Round((Width - Inset - Controls - Gap) * .54f);
        private float PackWidth => Width - Inset - Controls - Gap - TargetWidth;
        internal float LinkX => Inset + (ByPack ? PackWidth : TargetWidth) + Gap / 2f;
        internal Rect Target(Rect row) => new(ByPack ? LinkX + Gap / 2f : Inset, row.y, TargetWidth, row.height);
        internal Rect Pack(Rect row) => new(ByPack ? Inset : LinkX + Gap / 2f, row.y, PackWidth, row.height);
    }

    private static void Cell(Rect rect, string title, string detail, Color? tint = null)
    {
        using var align = new TextBlock(TextAnchor.MiddleLeft);
        float y = rect.center.y - (detail.Length == 0 ? 12f : 23f);
        Widgets.LabelEllipses(new Rect(rect.x, y, rect.width, 24f), title);
        if (detail.Length == 0) return;
        using var color = new TextBlock(tint ?? Muted);
        Widgets.LabelEllipses(new Rect(rect.x, y + 24f, rect.width, 22f), detail);
    }

    private sealed record Line(Assignments.Row Item, Texture2D Icon, string Identity, string Summary, string Detail, string Tip, bool Shaded)
    {
        internal float Height => Item.Continuation && Item.CanRemove ? 42f
            : Item.Fold.HasValue && !Item.Continuation ? 94f : 62f;
    }

    private readonly List<Line> lines = new();
    private IReadOnlyList<Assignments.Row>? measured;
    private PackGuide guide;
    private (SettingsTarget Target, string Key)? lastAssignment;
    private bool showNextStep;

    private void PrepareRows()
    {
        if (ReferenceEquals(measured, assignments.Rows)) return;
        lines.Clear();
        guide = PackGuide.None;
        showNextStep = false;
        SettingsDomain? checkedDomain = null;
        bool shaded = false;
        foreach (var item in assignments.Rows)
        {
            if (!item.Continuation) shaded = !shaded;
            var p = item.Pack;
            // Read the actual visible pair back. Alternatives and filtered-out rows should
            // never send players looking for an Assign button that isn't on screen.
            if (item.Domain is { } domain && p is { Available: true, HasBoundSounds: true })
            {
                if (p.Selected && lastAssignment == (domain.Target, p.Key)) showNextStep = true;
                if (!p.Selected && guide == PackGuide.None && !ReferenceEquals(domain, checkedDomain))
                {
                    checkedDomain = domain;
                    guide = domain.Guide;
                }
            }
            var d = item.Definition;
            var icon = item.Domain != null ? Thumbnail(item.Domain.Target) : pawnIcons.Get(d!.DefName, d.IsXenotype);
            string detail = p == null ? item.Source : item.Status;
            if (item.Alternative && p is { Selected: false }) detail = T("US.Panel.Alternative") + " · " + detail;
            if (p?.Recommendation != null) detail += " · " + T("US.Native.Recommended");
            string tip = string.Join("\n", new[] { item.Label, item.Identity, item.Source, d?.PackageId, item.Baseline?.PackageId,
                p?.Label, p?.Key, p?.Author, p?.Source, p?.Recommendation, item.Domain?.Status }.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct());
            lines.Add(new(item, icon, item.Identity, item.PackLabel, detail, tip, shaded));
        }
        measured = assignments.Rows;
    }
}
