using System;
using System.Linq;
using UniversalSqueaker.UI;
using UnityEngine;
using Verse;

namespace UniversalSqueaker;

internal sealed partial class NativeSettingsPage
{
    private enum Layer { Target, Defaults, MutedFallbacks }
    private Layer layer;
    private bool choosingSource;

    private SettingsCommand? Actions(Rect area, SettingsSnapshot state, IUsSettingsQueries queries, SettingsTarget selected)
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

        bool race = selected.Kind == SettingsKind.Pawn && selected.Child == "";
        float segment = area.width / (race ? 3f : 2f);
        void Choose(int index, Layer choice, string label)
        {
            if (!Option(new Rect(index * segment, area.y, segment, 32f), label, layer == choice)) return;
            layer = choice;
            choosingSource = false;
        }
        Choose(0, Layer.Target, T("US.Panel.ThisTarget"));
        Choose(1, Layer.Defaults, T("US.Panel.ClassDefaults") + " · " + T("US.Panel.Kind." + selected.Kind));
        if (race) Choose(2, Layer.MutedFallbacks, T("US.Native.MutedFallbacks"));
        area.yMin += 42f;
        if (layer == Layer.MutedFallbacks)
        {
            MutedFallbacks(area, selected, queries.Fallback(selected));
            return null;
        }
        bool defaults = layer == Layer.Defaults;
        var at = defaults ? new SettingsTarget(selected.Kind, "") : selected;
        var behavior = queries.Behavior(at);
        SettingsCommand? change = null;
        using var list = Details.Begin(area);
        list.Label(T(defaults ? "US.Native.DefaultsNote" : "US.Native.ActionsNote"), Muted);
        if (!defaults && behavior.CanChangeSource) Sources(list, selected, behavior);
        if (behavior.Status.Length != 0) list.Label(behavior.Status switch
        {
            "MissingBehaviorSource" => T("US.Native.MissingSource"),
            "UnreadableBehaviorConfig" => T("US.UI.SourceUnavailable"),
            _ => behavior.Status
        }, Gold);
        foreach (var action in behavior.Actions)
        {
            var enabled = action.Fields.OfType<ActionField<bool>>().FirstOrDefault(f => f.Key == SettingsField.Enabled);
            if (enabled == null)
            {
                list.Label(action.Label + " · " + action.Status);
                continue;
            }

            var row = Field(list, action.Label, enabled, action.Status);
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
                row = Field(list, FieldText.Label(volume.Key), volume);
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
                row = Field(list, FieldText.Label(scope.Key), scope);
                if (Option(Choice(row, 0), T("US.B.FieldInherit"), scope.Own == null))
                    change = new SetAction<BehaviorScope>(at, action.Id, scope.Key, null);
                int index = 1;
                if (scope.Choices != null)
                    foreach (var option in scope.Choices)
                        if (option != BehaviorScope.Disabled && Option(Choice(row, index++), FieldText.Value(option), scope.Own == option))
                            change = new SetAction<BehaviorScope>(at, action.Id, scope.Key, option);
            }
        }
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
        if (Button(title + " · " + (behavior.SourceId ?? inherit), T(choosingSource ? "US.Panel.Less" : "US.Panel.Change")))
            choosingSource = !choosingSource;
        if (!choosingSource) return;

        void Offer(string? id, string label)
        {
            bool active = behavior.SourceId == id;
            if (!Button(label, T(active ? "US.Native.CurrentSource" : "US.Panel.Choose"), active)) return;
            string targetLabel = T("US.Panel.Kind." + selected.Kind) + " · " + FieldText.Id(selected);
            string transition = (behavior.SourceId ?? inherit) + " → " + label;
            confirmation = new(title, targetLabel + "\n" + transition + "\n\n" + T("US.Native.ConfirmSource"),
                T(id == null ? "US.B.FieldInherit" : "US.Panel.Change"), new SetSource(selected, id));
        }
        Offer(null, inherit);
        foreach (var source in behavior.Sources) Offer(source.Key, source.Label);
    }

    // A fallback mute is not an action switch. Only an explicit request opens the table;
    // clearing one empty entry is a separate, immediate write, not a window-journal edit.
    private void MutedFallbacks(Rect area, SettingsTarget race, SettingsFallback table)
    {
        using var list = Details.Begin(area);
        if (table.Status != "") list.Label(table.Status);
        if (!table.Editable) return;
        if (!table.Exists || !table.Actions.Any(a => a.Own == ""))
        {
            list.Label(T("US.Native.NoMutedFallbacks"));
            return;
        }
        list.Label(T("US.Native.MutedNote"));
        foreach (var action in table.Actions)
        {
            if (action.Own != "") continue;
            var row = list.Take(Math.Max(44f, Text.CalcHeight(action.Label, list.Width - 220f)));
            CenterLabel(new Rect(0f, row.y, list.Width - 220f, row.height), action.Label);
            string restore = T("US.VF1.RestoreInherit");
            if (Widgets.ButtonText(new Rect(row.xMax - 206f, row.center.y - 17f, 206f, 34f), restore))
                confirmation = new(FieldText.Id(race) + " · " + action.Label, T("US.Native.UnmuteConfirm"),
                    restore, new SetFallback(race, action.Id, null));
        }
    }

    private static Rect Choice(Rect row, int index) => new(row.xMax - 314f + index * 102f, row.center.y - 16f, 102f, 32f);

    private static Rect Field<TValue>(ScrollList list, string label, ActionField<TValue> field,
        string status = "") where TValue : struct
    {
        string value = FieldText.Reading(field);
        string text = T("US.Panel.Effective") + " · " + value;
        if (field.Source != "") text += "  ·  " + FieldText.Source(field.Source);
        if (status != "") text += "  ·  " + status;
        float inset = field.Key == SettingsField.Enabled ? 8f : 24f;
        float w = list.Width - 328f - inset;
        float h = Text.CalcHeight(label, w);
        var rect = list.Take(h + Text.CalcHeight(text, w) + 16f);
        Widgets.DrawLineHorizontal(0f, rect.y, rect.width, Rule);
        if (field.Key != SettingsField.Enabled) Widgets.DrawBoxSolid(rect, Recess);
        Widgets.Label(new Rect(inset, rect.y + 8f, w, h), label);
        Secondary(new Rect(inset, rect.y + 8f + h, w, rect.height - h - 16f), text);
        return rect;
    }
}
