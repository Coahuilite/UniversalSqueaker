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

    private SettingsCommand? Actions(Rect area, SettingsSnapshot state, IUsSettingsQueries queries, SettingsTarget selected)
    {
        var domain = state.Domains.FirstOrDefault(x => x.Target == selected);
        if (Widgets.ButtonText(new Rect(0f, area.y, 102f, 34f), T("US.UI.Back")))
        {
            Navigate(Page.Packs);
            return null;
        }
        string name = (domain?.Label ?? selected.DefName) + " · " + T("US.Panel.Kind." + selected.Kind)
            + " · " + FieldText.Id(selected);
        float height = Math.Max(34f, Text.CalcHeight(name, area.width - 118f));
        CenterLabel(new Rect(118f, area.y, area.width - 118f, height), name);
        area.yMin += height + 12f;
        if (!state.Readable || domain?.Editable != true)
        {
            Note(ref area, domain?.Status ?? T("US.B.Unavailable"));
            return null;
        }

        bool race = selected.Kind == SettingsKind.Pawn && selected.Child == "";
        float width = race ? (area.width - 24f) / 3f : (area.width - 16f) / 2f;
        void Choose(int index, Layer choice, string label)
        {
            if (!Tab(new Rect(4f + index * (width + 8f), area.y, width, 30f), label, layer == choice)) return;
            layer = choice;
            details.Reset();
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
        using var list = details.Begin(area);
        list.Label(T(defaults ? "US.Native.DefaultsNote" : "US.Native.ActionsNote"));
        if (behavior.Status.Length != 0) list.Label(behavior.Status);
        foreach (var action in behavior.Actions)
        {
            var enabled = action.Fields.OfType<ActionField<bool>>().FirstOrDefault(f => f.Key == SettingsField.Enabled);
            if (enabled == null)
            {
                list.Label(action.Label + " · " + action.Status);
                continue;
            }

            var row = Field(list, action.Label, enabled, action.Status);
            if (Tab(Choice(row, 0), T("US.B.FieldInherit"), enabled.Own == null))
                change = new SetAction<bool>(at, action.Id, enabled.Key, null);
            if (Tab(Choice(row, 1), FieldText.Value(true), enabled.Own == true))
                change = new SetAction<bool>(at, action.Id, enabled.Key, true);
            if (Tab(Choice(row, 2), FieldText.Value(false), enabled.Own == false))
                change = new SetAction<bool>(at, action.Id, enabled.Key, false);

            // A saved zero or disabled scope is independent of Enabled. Offer a one-field
            // repair, never a row reset. Keep the way back to inheritance after a repair.
            var volume = action.Fields.OfType<ActionField<double>>().FirstOrDefault(f => f.Key == SettingsField.Volume);
            if (volume != null && (volume.Own.HasValue || volume.Effective == 0))
            {
                row = Field(list, FieldText.Label(volume.Key), volume);
                if (Tab(Choice(row, 0), T("US.B.FieldInherit"), volume.Own == null))
                    change = new SetAction<double>(at, action.Id, volume.Key, null);
                if (volume.Effective == 0 && Tab(Choice(row, 1), "1×", false))
                    change = new SetAction<double>(at, action.Id, volume.Key, 1d);
            }
            var scope = action.Fields.OfType<ActionField<BehaviorScope>>().FirstOrDefault(f => f.Key == SettingsField.Scope);
            if (scope != null && (scope.Own.HasValue || scope.Effective == BehaviorScope.Disabled))
            {
                row = Field(list, FieldText.Label(scope.Key), scope);
                if (Tab(Choice(row, 0), T("US.B.FieldInherit"), scope.Own == null))
                    change = new SetAction<BehaviorScope>(at, action.Id, scope.Key, null);
                int index = 1;
                if (scope.Choices != null)
                    foreach (var option in scope.Choices)
                        if (option != BehaviorScope.Disabled && Tab(Choice(row, index++), FieldText.Value(option), scope.Own == option))
                            change = new SetAction<BehaviorScope>(at, action.Id, scope.Key, option);
            }
        }
        return change;
    }

    // A fallback mute is not an action switch. Only an explicit request opens the table;
    // clearing one empty entry is a separate, immediate write, not a window-journal edit.
    private void MutedFallbacks(Rect area, SettingsTarget race, SettingsFallback table)
    {
        using var list = details.Begin(area);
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

    private static Rect Choice(Rect row, int index) => new(row.xMax - 314f + index * 104f, row.center.y - 15f, 96f, 30f);

    private static Rect Field<TValue>(ScrollList list, string label, ActionField<TValue> field,
        string status = "") where TValue : struct
    {
        string value = field.Effective.HasValue ? FieldText.Value(field.Effective.Value) : "—";
        string text = T("US.Panel.Effective") + " · " + value;
        if (field.Source != "") text += "  ·  " + FieldText.Source(field.Source);
        if (status != "") text += "  ·  " + status;
        float w = list.Width - 336f;
        float h = Text.CalcHeight(label, w);
        var rect = list.Take(h + Text.CalcHeight(text, w) + 12f);
        if (field.Key != SettingsField.Enabled) Widgets.DrawLightHighlight(rect);
        Widgets.Label(new Rect(8f, rect.y + 6f, w, h), label);
        Secondary(new Rect(8f, rect.y + 6f + h, w, rect.height - h - 12f), text);
        return rect;
    }
}
