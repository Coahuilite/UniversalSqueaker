using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UniversalSqueaker.UI;
using UnityEngine;
using Verse;

namespace UniversalSqueaker;

internal sealed partial class NativeSettingsPage
{
    private enum Layer { Target, Defaults }
    private Layer layer;
    private bool choosingSource;
    private readonly QuickSearchWidget actionSearch = new() { maxSearchTextLength = 512 };
    private readonly HashSet<string> expandedGroups = new(StringComparer.Ordinal);
    private bool allActions;
    private SettingsBehavior? indexedBehavior;
    private SettingsAction[] relevant = Array.Empty<SettingsAction>();
    private readonly record struct ActionRow(SettingsAction Action, int Depth, int Count);
    private readonly List<ActionRow> actionRows = new();
    private IReadOnlyList<SettingsAction>? grouped;
    private string actionQuery = "";

    private void ActionFilter(ref Rect area, SettingsBehavior behavior, bool defaults)
    {
        if (!ReferenceEquals(indexedBehavior, behavior))
        {
            indexedBehavior = behavior;
            relevant = behavior.Actions.Where(a => a.Relevant || a.HasOverride || a.Status != ""
                || behavior.BoundActions.Contains(a.Id)).ToArray();
        }
        string previous = actionSearch.filter.Text;
        float width = defaults ? area.width : area.width - 336f;
        SearchBox(actionSearch, new Rect(0f, area.y, width, 30f), "US.Native.ActionSearch");
        string query = actionSearch.filter.Text.Trim();
        if (previous != actionSearch.filter.Text) Details.Reset();
        // A search always spans the entire catalogue, even inside a collapsed branch.
        bool full = defaults || allActions || query.Length != 0 || relevant.Length == 0;
        if (!defaults && relevant.Length != 0)
        {
            if (Option(new Rect(width + 12f, area.y, 162f, 32f), T("US.Native.Related") + " · " + relevant.Length, !full))
            {
                actionSearch.Reset();
                query = "";
                full = allActions = false;
                Details.Reset();
            }
            if (Option(new Rect(width + 174f, area.y, 162f, 32f), T("US.Native.AllActions") + " · " + behavior.Actions.Count, full))
            {
                full = allActions = true;
                Details.Reset();
            }
        }
        else if (!defaults)
            CenterLabel(new Rect(width + 24f, area.y, 312f, 32f), T("US.Native.AllActions") + " · " + behavior.Actions.Count, Muted);
        area.yMin += 40f;
        var rows = full ? behavior.Actions : relevant;
        if (ReferenceEquals(grouped, rows) && actionQuery == query) return;
        grouped = rows;
        actionQuery = query;
        actionRows.Clear();
        if (full)
        {
            foreach (var item in rows)
                if (query.Length == 0 || item.Id.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || item.Label.Contains(query, StringComparison.OrdinalIgnoreCase))
                    actionRows.Add(new(item, 0, 0));
            return;
        }

        // Pin overrides and problems with their ancestors. Never offer to expand
        // a group whose children are already all visible.
        var byId = rows.ToDictionary(a => a.Id, StringComparer.Ordinal);
        var children = rows.ToLookup(a => a.Parent != null && byId.ContainsKey(a.Parent) ? a.Parent : "", StringComparer.Ordinal);
        var pinned = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in rows.Where(a => a.HasOverride || a.Status != ""))
        {
            SettingsAction? row = item;
            while (row != null && pinned.Add(row.Id))
                row = row.Parent == null ? null : byId.GetValueOrDefault(row.Parent);
        }
        foreach (var root in children[""]) Append(root, 0);

        void Append(SettingsAction action, int depth)
        {
            var branch = children[action.Id];
            int count = branch.Count(child => !pinned.Contains(child.Id));
            actionRows.Add(new(action, depth, count));
            bool open = expandedGroups.Contains(action.Id);
            foreach (var child in branch)
                if (open || pinned.Contains(child.Id)) Append(child, depth + 1);
        }
    }

    private SettingsCommand? Actions(Rect area, SettingsSnapshot state, IUsRuntimeQueries queries, SettingsTarget selected)
    {
        var domain = state.Domains.FirstOrDefault(x => x.Target == selected);
        if (Option(new Rect(0f, area.y + 5f, 102f, 34f), T("US.UI.Back")))
        {
            Navigate(Page.Packs);
            return null;
        }
        string name = domain?.Label ?? selected.DefName;
        string id = FieldText.Id(selected);
        string context = T("US.Panel.Kind." + selected.Kind) + (id == name ? "" : " · " + id);
        float width = area.width - 118f;
        float h = Text.CalcHeight(name, width);
        float sub = Text.CalcHeight(context, width);
        CenterLabel(new Rect(118f, area.y, width, h), name, Gold);
        Secondary(new Rect(118f, area.y + h, width, sub), context);
        area.yMin += Math.Max(44f, h + sub) + 10f;
        if (!state.Readable || domain?.Editable != true)
        {
            Note(ref area, domain?.Status ?? T("US.B.Unavailable"));
            return null;
        }

        float segment = area.width / 2f;
        void Choose(int index, Layer choice, string label)
        {
            if (!Option(new Rect(index * segment, area.y, segment, 32f), label, layer == choice)) return;
            layer = choice;
            choosingSource = false;
            actionSearch.Reset();
            expandedGroups.Clear();
            Details.Reset();
        }
        Choose(0, Layer.Target, T("US.Panel.ThisTarget"));
        Choose(1, Layer.Defaults, T("US.Panel.ClassDefaults") + " · " + T("US.Panel.Kind." + selected.Kind));
        area.yMin += 42f;
        bool defaults = layer == Layer.Defaults;
        var at = defaults ? new SettingsTarget(selected.Kind, "") : selected;
        var behavior = queries.Behavior(at);
        SettingsCommand? change = null;
        ActionFilter(ref area, behavior, defaults);
        using var list = Details.Begin(area);
        list.Label(T(defaults ? "US.Native.DefaultsNote" : "US.Native.ActionsNote"), Muted);
        if (!defaults && behavior.CanChangeSource) Sources(list, selected, behavior);
        if (behavior.Status.Length != 0) list.Label(behavior.Status switch
        {
            "MissingBehaviorSource" => T("US.Native.MissingSource"),
            "SourceTimingRejected" => T("US.UI.SourceTimingRejected"),
            "UnreadableBehaviorConfig" => T("US.UI.SourceUnavailable"),
            _ => behavior.Status
        }, Gold);
        if (behavior.RejectedTiming && behavior.Status != "SourceTimingRejected")
            list.Label(T("US.UI.SourceTimingRejected"), Gold);
        foreach (var (action, depth, count) in actionRows)
        {
            string label = action.Id == action.Label ? action.Id : action.Label + "  ·  " + action.Id;
            var enabled = action.Fields.OfType<ActionField<bool>>().FirstOrDefault(f => f.Key == SettingsField.Enabled);
            if (enabled == null)
            {
                list.Label(label + " · " + action.Status, Gold);
                continue;
            }

            var row = Field(list, label, enabled, action.Status, depth, count != 0);
            if (count != 0)
            {
                bool open = expandedGroups.Contains(action.Id);
                var fold = new Rect(row.xMax - 392f, row.center.y - 16f, 68f, 32f);
                if (Option(fold, (open ? "− " : "+ ") + count))
                {
                    if (open) expandedGroups.Remove(action.Id);
                    else expandedGroups.Add(action.Id);
                    grouped = null;
                }
            }
            if (Option(Choice(row, 0), T("US.B.FieldInherit"), enabled.Own == null))
                change = new SetAction<bool>(at, action.Id, enabled.Key, null);
            if (Option(Choice(row, 1), FieldText.Value(true), enabled.Own == true))
                change = new SetAction<bool>(at, action.Id, enabled.Key, true);
            if (Option(Choice(row, 2), FieldText.Value(false), enabled.Own == false))
                change = new SetAction<bool>(at, action.Id, enabled.Key, false);

            // A saved zero or disabled scope is independent of Enabled. Offer a one-field
            // repair, never a row reset. Keep the way back to inheritance after a repair.
            var volume = action.Fields.OfType<ActionField<double>>().FirstOrDefault(f => f.Key == SettingsField.Volume);
            if (volume != null && (volume.Own.HasValue || volume.Effective == 0))
            {
                row = Field(list, FieldText.Label(volume.Key), volume, depth: depth);
                if (Option(Choice(row, 0), T("US.B.FieldInherit"), volume.Own == null))
                    change = new SetAction<double>(at, action.Id, volume.Key, null);
                if (volume.Effective == 0 && Option(Choice(row, 1), "1×", false))
                    change = new SetAction<double>(at, action.Id, volume.Key, 1d);
            }
            var scope = action.Fields.OfType<ActionField<BehaviorScope>>().FirstOrDefault(f => f.Key == SettingsField.Scope);
            // A command-only inherited scope can explain silence before the first edit.
            if (scope != null && (scope.Own.HasValue || scope.Effective == BehaviorScope.Disabled
                || scope.Choices?.Count(choice => choice != BehaviorScope.Disabled) > 1))
            {
                row = Field(list, FieldText.Label(scope.Key), scope, depth: depth);
                if (Option(Choice(row, 0), T("US.B.FieldInherit"), scope.Own == null))
                    change = new SetAction<BehaviorScope>(at, action.Id, scope.Key, null);
                int index = 1;
                if (scope.Choices != null)
                    foreach (var option in scope.Choices)
                        if (option != BehaviorScope.Disabled && Option(Choice(row, index++), FieldText.Value(option), scope.Own == option))
                            change = new SetAction<BehaviorScope>(at, action.Id, scope.Key, option);
            }
        }
        actionSearch.noResultsMatched = actionRows.Count == 0 && actionSearch.filter.Active;
        if (actionRows.Count == 0) list.Label(T("US.Panel.NoMatches"), Muted);
        return change;
    }

    // Only an explicit choice changes a binding. The kernel validates this target
    // and persists the candidate before adopting it, including when clearing it.
    private void Sources(ScrollList list, SettingsTarget selected, SettingsBehavior behavior)
    {
        string inherit = T("US.UI.SourceInherit");
        string title = T("US.UI.SourceStatus");
        bool Button(string label, string caption, bool active = false)
        {
            float width = list.Width - 142f;
            var row = list.Take(Math.Max(42f, Text.CalcHeight(label, width) + 8f));
            if (!list.Visible(row)) return false;
            CenterLabel(new Rect(0f, row.y, width, row.height), label);
            return Option(new Rect(row.xMax - 132f, row.center.y - 16f, 124f, 32f), caption, active);
        }
        if (Button(title + " · " + SourceLabel(behavior), T(choosingSource ? "US.Panel.Less" : "US.Panel.Change")))
            choosingSource = !choosingSource;
        if (!choosingSource) return;

        void Offer(SettingsOption? option)
        {
            bool active = !behavior.Unconfigured && behavior.SourceId == option?.Key;
            if (Button(option?.Label ?? inherit, T(active ? "US.Native.CurrentSource" : "US.Panel.Choose"), active))
                ConfirmSource(selected, behavior, option);
        }
        Offer(null);
        foreach (var source in behavior.Sources) Offer(source);
    }

    private static string SourceLabel(SettingsBehavior behavior) => behavior.SourceId
        ?? T(behavior.Unconfigured ? "US.UI.SourceUnconfigured" : "US.UI.SourceInherit");

    private void ConfirmSource(SettingsTarget selected, SettingsBehavior behavior, SettingsOption? option,
        SettingsPack? pack = null)
    {
        string title = T("US.UI.SourceStatus");
        string targetLabel = T("US.Panel.Kind." + selected.Kind) + " · " + FieldText.Id(selected);
        string text = targetLabel + "\n";
        if (pack != null) text += T("US.Native.Recommended") + " · " + pack.Label + " (" + pack.Key + ")\n";
        text += SourceLabel(behavior) + " → " + (option?.Label ?? T("US.UI.SourceInherit"));
        var keys = behavior.BoundActions.Concat(option?.Actions ?? Array.Empty<string>()).Distinct(StringComparer.Ordinal);
        var names = behavior.Actions.ToDictionary(a => a.Id, a => a.Label, StringComparer.Ordinal);
        var affected = keys.Select(k => names.TryGetValue(k, out string? name) && k != name
            ? name + " (" + k + ")" : k).ToArray();
        if (affected.Length != 0) text += "\n\n" + T("US.Native.SourceActions") + "\n" + string.Join(", ", affected);
        confirmation = new(title, text + "\n\n" + T("US.Native.ConfirmSource"),
            T(option == null ? "US.B.FieldInherit" : "US.Panel.Change"), new SetSource(selected, option?.Key));
    }

    private static Rect Choice(Rect row, int index) => new(row.xMax - 314f + index * 102f, row.center.y - 16f, 102f, 32f);

    private static Rect Field<TValue>(ScrollList list, string label, ActionField<TValue> field,
        string status = "", int depth = 0, bool group = false) where TValue : struct
    {
        string value = FieldText.Reading(field);
        string text = T("US.Panel.Effective") + " · " + value;
        if (field.Source != "") text += "  ·  " + FieldText.Source(field.Source);
        if (status != "") text += "  ·  " + status;
        float inset = (field.Key == SettingsField.Enabled ? 8f : 24f) + Math.Min(3, depth) * 16f;
        float w = list.Width - (group ? 406f : 328f) - inset;
        float h = Text.CalcHeight(label, w);
        var rect = list.Take(h + Text.CalcHeight(text, w) + 16f);
        Widgets.DrawLineHorizontal(0f, rect.y, rect.width, Rule);
        if (field.Key != SettingsField.Enabled) Widgets.DrawBoxSolid(rect, Recess);
        Widgets.Label(new Rect(inset, rect.y + 8f, w, h), label);
        Secondary(new Rect(inset, rect.y + 8f + h, w, rect.height - h - 16f), text);
        return rect;
    }
}
