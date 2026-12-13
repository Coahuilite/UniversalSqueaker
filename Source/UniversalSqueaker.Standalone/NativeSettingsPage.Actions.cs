using System;
using System.Linq;
using UniversalSqueaker.UI;
using UnityEngine;
using Verse;

namespace UniversalSqueaker;

internal sealed partial class NativeSettingsPage
{
    private bool defaults;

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

        float half = (area.width - 16f) / 2f;
        bool exact = Tab(new Rect(4f, area.y, half, 30f), T("US.Panel.ThisTarget"), !defaults);
        bool shared = Tab(new Rect(12f + half, area.y, half, 30f), T("US.Panel.ClassDefaults") + " · " +
            T("US.Panel.Kind." + selected.Kind), defaults);
        if (exact || shared)
        {
            defaults = shared;
            details.Reset();
        }
        area.yMin += 42f;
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
