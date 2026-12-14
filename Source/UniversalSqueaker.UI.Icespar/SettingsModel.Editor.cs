using System.Globalization;

namespace UniversalSqueaker.UI.Icespar;

internal sealed partial class SettingsModel
{
    private sealed record Dialog(string Title, string Detail, string Accept = "", Func<bool>? Confirm = null,
        bool Input = false);
    private Dialog? dialog;
    private string draft = "";

    private void DrawDialog(Dialog current)
    {
        captions[Caption.Prompt] = current.Title;
        captions[Caption.Description] = current.Detail;
        captions[Caption.Value] = draft;
        flags[Flag.HasInput] = current.Input;
        flags[Flag.CanAccept] = current.Confirm != null;
        Button(Click.Cancel, T(current.Confirm == null ? "US.UI.Back" : "US.Common.Cancel"), Dismiss);
        if (current.Confirm != null)
            Button(Click.Accept, current.Accept, () =>
            {
                if (current.Confirm() && ReferenceEquals(dialog, current)) Dismiss();
            });
    }

    private void Dismiss()
    {
        dialog = null;
        draft = "";
        valueOperation = null;
    }

    private void Ask(string label, string message, SettingsCommand command)
        => dialog = new(label, message, T("US.Panel.Confirm"), () => Send(command));

    private void Edit(string label, string message, string initial, Func<string, SettingsCommand?> parse,
        string error = "US.UI.RowInvalid")
    {
        draft = initial;
        valueOperation = null;
        dialog = new(label, message, T("US.Panel.Apply"), () =>
        {
            var command = parse(draft.Trim());
            if (command != null) return Send(command);
            receipt = T(error);
            return false;
        }, Input: true);
    }

    private static bool Number(string text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);

    private void Choices<TValue>(SettingsTarget t, SettingsAction action, ActionField<TValue> field, string label, string detail,
        IReadOnlyList<TValue> choices) where TValue : struct
    {
        var values = field.Choices ?? choices;
        var own = field.Own;
        if (screen != Screen.FieldChoices)
        {
            AddField(t, action, field, label, () =>
            {
                selectedField = field.Key;
                Navigate(Screen.FieldChoices);
            });
            return;
        }
        void Choice(TValue? next)
        {
            bool active = Nullable.Equals(own, next);
            string name = next.HasValue ? FieldText.Value(next.Value)
                : T(active ? "US.Ice.Inherited" : "US.Tuning.RestoreInherit");
            items.Add(new("choice:" + field.Key + ":" + next, Mark(active, name), active ? detail : "",
                T(active ? "US.B.Selected" : "US.Panel.Choose"), Writable(() =>
                {
                    if (active || Send(new SetAction<TValue>(t, action.Id, field.Key, next))) Navigate(Screen.Fields);
                }), Selected: active));
        }
        Choice(null);
        foreach (var value in values) Choice(value);
    }

    private void AddField<TValue>(SettingsTarget t, SettingsAction action, ActionField<TValue> field, string label,
        Action edit) where TValue : struct
    {
        bool enabled = state.Readable && (t.DefName == "" || Domain?.Editable == true);
        var icon = field.Key switch
        {
            SettingsField.Enabled => RadioArt.Icon.Power,
            SettingsField.Volume => RadioArt.Icon.Speaker,
            SettingsField.Pitch => RadioArt.Icon.Pitch,
            SettingsField.InteractionIntervalSeconds or SettingsField.SimulationIntervalTicks => RadioArt.Icon.Clock,
            _ => RadioArt.Icon.Faders
        };
        string detail = T(field.Own.HasValue ? "US.Ice.Override" : "US.Ice.Inherited");
        if (field.Own is { } own && !Nullable.Equals(field.Own, field.Effective))
            detail += "  " + FieldText.Value(own);
        if (field.Source.Length > 0) detail += "   ·   " + FieldText.Source(field.Source);
        bool canInherit = enabled && field.Own.HasValue;
        items.Add(new(Address(t) + "/" + action.Id + "/" + field.Key,
            label, detail, T("US.Panel.Edit"), enabled ? edit : null,
            T(canInherit ? "US.Tuning.RestoreInherit" : "US.Panel.Effective"),
            canInherit ? () => Send(new SetAction<TValue>(t, action.Id, field.Key, null)) : null,
            Dial: new(icon, Reading(field))));
    }

    private static string Reading<TValue>(ActionField<TValue> field) where TValue : struct
    {
        if (field.Effective is not { } value) return "—";
        string number = FieldText.Value(value);
        return field.Key switch
        {
            SettingsField.Volume or SettingsField.Pitch => number + "×",
            SettingsField.InteractionIntervalSeconds => number + " s",
            _ => number
        };
    }

    private static string Detail<TValue>(ActionField<TValue> field) where TValue : struct =>
        T("US.Panel.Effective") + "  " + Reading(field)
        + (field.Source.Length == 0 ? "" : "   ·   " + FieldText.Source(field.Source));

    private void AddField(SettingsTarget t, SettingsAction action, ActionField field, string context)
    {
        string label = FieldText.Label(field.Key);
        string title = action.Label + "   ·   " + label;
        string Instructions(string effective) =>
            context + "\n" + effective + "\n\n" + T("US.Ice.Input." + field.Key);
        switch (field)
        {
            case ActionField<bool> flag:
                Choices(t, action, flag, label, Detail(flag), [true, false]);
                break;
            case ActionField<BehaviorScope> scope:
                Choices(t, action, scope, label, Detail(scope), Enum.GetValues<BehaviorScope>());
                break;
            case ActionField<EatPhase> phase:
                Choices(t, action, phase, label, Detail(phase), Enum.GetValues<EatPhase>());
                break;
            case ActionField<EatNutritionScope> nutrition:
                Choices(t, action, nutrition, label, Detail(nutrition), Enum.GetValues<EatNutritionScope>());
                break;
            case ActionField<EatDrugScope> drugs:
                Choices(t, action, drugs, label, Detail(drugs), Enum.GetValues<EatDrugScope>());
                break;
            case ActionField<long> ticks:
                string tickValue = ticks.Own?.ToString(CultureInfo.InvariantCulture) ?? "";
                AddField(t, action, ticks, label, () =>
                    Edit(title, Instructions(Detail(ticks)), tickValue, s => s.Length == 0
                        ? new SetAction<long>(t, action.Id, ticks.Key, null)
                        : long.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out long n)
                            ? new SetAction<long>(t, action.Id, ticks.Key, n) : null, "US.Ice.Input." + field.Key));
                break;
            case ActionField<double> number:
                AddField(t, action, number, label, () => EditNumber(t, action, number, context));
                break;
        }
    }

    private void EditNumber(SettingsTarget t, SettingsAction action, ActionField<double> number, string context)
    {
        string title = action.Label + "   ·   " + FieldText.Label(number.Key);
        string help = "US.Ice.Input." + number.Key;
        string instructions = context + "\n" + Detail(number) + "\n\n" + T(help);
        string value = number.Own?.ToString("R", CultureInfo.InvariantCulture) ?? "";
        Edit(title, instructions, value, s =>
        {
            if (s.Length == 0) return new SetAction<double>(t, action.Id, number.Key, null);
            if (!Number(s, out double n) || n < 0 || number.Key == SettingsField.Pitch && n == 0) return null;
            return new SetAction<double>(t, action.Id, number.Key, n);
        }, help);
    }
}
