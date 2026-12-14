using ProjectCalcite.Core.Contracts;

namespace UniversalSqueaker.UI.Icespar;

internal sealed partial class SettingsModel
{
    // The inspector follows a visible pair; the edits belong to its target, never to
    // a pack or a row number. It doesn't replace the full action browser's selection.
    private string? mixing;
    private Dictionary<string, MixerRow> mixer = new(StringComparer.Ordinal);
    private BindingListSnapshot mixerList;

    private SettingsAction? Selection(SettingsDomain d) => state.Readable && d.Editable
        ? queries.Behavior(d.Target).Actions.FirstOrDefault(a => a.Id == CoreActions.Select)
        : null;

    private void Tune(string key, SettingsDomain d)
    {
        expanded = null;
        if (mixing == key) mixing = null;
        else if (Selection(d)?.Fields.Any(QuickField) == true) mixing = key;
        else SelectTarget(d.Target);
    }

    private static bool QuickField(ActionField field) =>
        field is ActionField<bool> { Key: SettingsField.Enabled }
            or ActionField<double> { Key: SettingsField.Volume or SettingsField.Pitch or SettingsField.InteractionIntervalSeconds };

    private void BindMixer(Item[] visible)
    {
        var next = new Dictionary<string, MixerRow>(StringComparer.Ordinal);
        if (mixing != null && visible.FirstOrDefault(i => i.Key == mixing)?.Patch?.Domain is { } domain &&
            Selection(domain) is { } action)
        {
            foreach (var field in action.Fields.Where(QuickField))
            {
                string key = Address(domain.Target) + "/" + action.Id + "/" + field.Key;
                if (!mixer.TryGetValue(key, out var row)) row = new MixerRow(this, key);
                row.Update(domain, action, field);
                next.Add(key, row);
            }
            captions[Caption.MixTitle] = domain.Label + "  ·  " + action.Label;
            captions[Caption.MixNote] = T("US.Ice.MixNote");
            Button(Click.Done, T("US.Ice.Hide"), () => mixing = null);
            Button(Click.FullTuning, T("US.Ice.FullTuning"), () => SelectTarget(domain.Target));
        }
        mixer = next;
        if (mixerList.Keys.IsDefault || !mixerList.Keys.SequenceEqual(next.Keys))
            mixerList = new(mixerList.Revision + 1, [.. next.Keys]);
        flags[Flag.ShowMixer] = mixer.Count > 0;
        if (mixer.Count == 0) mixing = null;
    }

    private sealed class MixerRow(SettingsModel model, string key) : IBindingSource
    {
        internal static readonly BindingSchema Schema = new([
            new("Field", BindingValueType.String), new("Source", BindingValueType.String),
            new("ValueText", BindingValueType.String), new("Down", BindingValueType.String),
            new("Up", BindingValueType.String), new("Overridden", BindingValueType.Boolean),
            new("Inherited", BindingValueType.Boolean), new("Numeric", BindingValueType.Boolean),
            new("CanDown", BindingValueType.Boolean), new("NoDown", BindingValueType.Boolean),
            new("CanUp", BindingValueType.Boolean), new("NoUp", BindingValueType.Boolean)],
            [new("Lower", []), new("Raise", []), new("Exact", []), new("Restore", [])]);

        private readonly BindingSourceId id = new(RootId.Value + "/mixer/" + key);
        private long stamp;
        private ActionField? field;
        private string label = "", reading = "";
        private Action? down, up, exact, restore;

        public BindingSourceStamp CurrentStamp => new(id, stamp);

        internal void Update(SettingsDomain domain, SettingsAction action, ActionField current)
        {
            if (field != current) stamp = model.revision;
            field = current;
            var t = domain.Target;
            label = FieldText.Label(current.Key);
            down = up = exact = restore = null;
            if (current is ActionField<bool> toggle)
            {
                reading = Reading(toggle);
                label += "  ·  " + reading;
                Action? Set(bool value) => toggle.Own == value || toggle.Choices?.Contains(value) == false
                    ? null : () => model.Send(new SetAction<bool>(t, action.Id, toggle.Key, value));
                down = Set(false);
                up = Set(true);
                if (toggle.Own.HasValue)
                    restore = () => model.Send(new SetAction<bool>(t, action.Id, toggle.Key, null));
                return;
            }

            var number = (ActionField<double>)current;
            if (number.Key == SettingsField.InteractionIntervalSeconds) label = T("US.Ice.Interval");
            reading = Reading(number);
            exact = () => model.EditNumber(t, action, number, Name(domain));
            if (number.Own.HasValue)
                restore = () => model.Send(new SetAction<double>(t, action.Id, number.Key, null));
            if ((number.Own ?? number.Effective) is not { } value) return;

            Action? Step(double delta)
            {
                // Avoid exposing binary tails on tenths; exact input keeps its full precision.
                double n = Math.Round(Math.Max(0, value + delta), 12);
                if (n == value || number.Key == SettingsField.Pitch && n == 0) return null;
                return () => model.Send(new SetAction<double>(t, action.Id, number.Key, n));
            }
            down = Step(-0.1);
            up = Step(0.1);
        }

        public BindingReadResult<string> Read(BindingSlot<string> slot) =>
            BindingReadResult<string>.Success(slot.Index switch
            {
                0 => label, 1 => T(restore == null ? "US.Ice.Inherited" : "US.Tuning.RestoreInherit"),
                2 => reading, 3 => exact == null ? On(false) : "−", 4 => exact == null ? On(true) : "+",
                _ => ""
            });

        public BindingReadResult<bool> Read(BindingSlot<bool> slot) =>
            BindingReadResult<bool>.Success(slot.Index switch
            {
                0 => restore != null, 1 => restore == null, 2 => exact != null,
                3 => down != null, 4 => down == null, 5 => up != null, 6 => up == null,
                _ => false
            });

        public BindingProviderOutcome Request(in BindingInvocation invocation)
        {
            if (model.stopped || model.dialog != null || invocation.ReadView?.Stamp != CurrentStamp ||
                !ReferenceEquals(model.mixer.GetValueOrDefault(key), this)) return BindingProviderOutcome.Rejected;
            var write = invocation.Action.Index switch { 0 => down, 1 => up, 2 => exact, 3 => restore, _ => null };
            return write == null ? BindingProviderOutcome.Rejected : model.Run(write);
        }
    }
}
