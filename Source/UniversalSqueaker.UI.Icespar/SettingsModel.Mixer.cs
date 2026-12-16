using Icespar.Core.Contracts;

namespace UniversalSqueaker.UI.Icespar;

internal sealed partial class SettingsModel
{
    // A filter can hide the target, but cannot retarget an edit. The temporary
    // pack details and the full action browser own separate selections.
    private SettingsTarget? mixing;
    private Dictionary<string, MixerRow> mixer = new(StringComparer.Ordinal);
    private BindingListSnapshot mixerList;

    private SettingsAction? Selection(SettingsDomain d) => state.Readable && d.Editable
        ? queries.Behavior(d.Target).Actions.FirstOrDefault(a => a.Id == CoreActions.Select)
        : null;

    private void Tune(SettingsDomain d)
    {
        if (Selection(d)?.Fields.Any(QuickField) == true) mixing = d.Target;
        else SelectTarget(d.Target);
    }

    // A peek describes the other target's settings, not playback or a pack preview.
    private string CompareSelection(SettingsDomain other)
    {
        if (mixing == null || mixing == other.Target || Selection(other) is not { Status.Length: 0 } action)
            return "";
        var parts = new List<string>();
        foreach (var field in action.Fields)
        {
            if (field is ActionField<bool> { Key: SettingsField.Enabled, Effective: { } enabled })
                parts.Add(T("US.Ice.Dial.Enabled") + "  " + On(enabled));
            if (field is ActionField<double> { Key: SettingsField.Volume or SettingsField.Pitch, Effective: not null } number)
                parts.Add(T("US.Ice.Dial." + number.Key) + "  " + FieldText.Reading(number));
        }
        return string.Join("   ·   ", parts);
    }

    private static bool QuickField(ActionField field) =>
        field is ActionField<bool> { Key: SettingsField.Enabled }
            or ActionField<double> { Key: SettingsField.Volume or SettingsField.Pitch or SettingsField.InteractionIntervalSeconds };

    private void BindMixer()
    {
        if (screen != Screen.Voices) return;
        var next = new Dictionary<string, MixerRow>(StringComparer.Ordinal);
        if (mixing is { } subject &&
            state.Domains.FirstOrDefault(d => d.Target == subject) is { } domain && Selection(domain) is { } action)
        {
            foreach (var field in action.Fields.Where(QuickField))
            {
                string key = FieldKey(domain.Target, action, field);
                if (!mixer.TryGetValue(key, out var row)) row = new MixerRow(this, key);
                row.Update(domain, action, field);
                next.Add(key, row);
            }
            string title = FieldText.Excerpt(domain.Label, 136, subject.Child);
            bool ambiguous = state.Domains.Any(d => d.Target != subject && d.Label == domain.Label);
            captions[Caption.MixTitle] = title;
            captions[Caption.MixAction] = FieldText.Excerpt((ambiguous ? Id(subject) : Kind(subject.Kind))
                + "  ·  " + action.Label, 158, subject.Child);
            captions[Caption.MixNote] = ambiguous || title != domain.Label ? domain.Label + "  ·  " + Id(subject)
                : T("US.Ice.MixNote");
            Button(Click.Done, T(wide ? "US.Ice.HideMixer" : "US.UI.Back"), () => mixing = null);
            Button(Click.FullTuning, T("US.Ice.FullTuning"), () => SelectTarget(domain.Target));
        }
        mixer = next;
        if (mixerList.Keys.IsDefault || !mixerList.Keys.SequenceEqual(next.Keys))
            mixerList = new(mixerList.Revision + 1, [.. next.Keys]);
        if (mixer.Count == 0) mixing = null;
    }

    private sealed class MixerRow(SettingsModel model, string key) : IBindingSource, ITextWriteSource, IValueReader<float>
    {
        internal static readonly BindingSchema Schema = new([
            new("Field", BindingValueType.String), new("Source", BindingValueType.String),
            new("ValueText", BindingValueType.String), new("Down", BindingValueType.String),
            new("Up", BindingValueType.String), new("EditText", BindingValueType.String),
            new("EditHint", BindingValueType.String),
            new("ApplyLabel", BindingValueType.String),
            new("Overridden", BindingValueType.Boolean),
            new("Inherited", BindingValueType.Boolean), new("Numeric", BindingValueType.Boolean),
            new("CanDown", BindingValueType.Boolean), new("NoDown", BindingValueType.Boolean),
            new("CanUp", BindingValueType.Boolean), new("NoUp", BindingValueType.Boolean),
            new("Switch", BindingValueType.Boolean), new("IsOff", BindingValueType.Boolean),
            new("IsOn", BindingValueType.Boolean), new("Meter", BindingValueType.Boolean),
            new("Editing", BindingValueType.Boolean), new("Stepping", BindingValueType.Boolean),
            new("RetryEdit", BindingValueType.Boolean),
            new("Level", BindingValueType.Number)],
            [new("Lower", []), new("Raise", []), new("Exact", []), new("Restore", []), new("ApplyEdit", [])], [new("SetEdit")]);

        private readonly BindingSourceId id = new(RootId.Value + "/mixer/" + key);
        private long stamp;
        private ActionField? field;
        private string? edit;
        private bool retry;
        private string label = "", reading = "";
        private Action? down, up, exact, restore;

        public BindingSourceStamp CurrentStamp => new(id, stamp);

        internal void Update(SettingsDomain domain, SettingsAction action, ActionField current)
        {
            var text = model.TextFor(key);
            bool review = text != null && model.Draft?.RequiresDecision == true;
            if (field != current || text != edit || retry != review) stamp = model.revision;
            edit = text;
            retry = review;
            field = current;
            var t = domain.Target;
            label = T("US.Ice.Dial." + current.Key);
            down = up = exact = restore = null;
            if (current is ActionField<bool> toggle)
            {
                reading = T("US.Panel.Effective") + "  " + FieldText.Reading(toggle);
                Action? Set(bool value) => toggle.Own == value || toggle.Choices?.Contains(value) == false
                    ? null : () => model.Send(new SetAction<bool>(t, action.Id, toggle.Key, value));
                down = Set(false);
                up = Set(true);
                if (toggle.Own.HasValue)
                    restore = () => model.Send(new SetAction<bool>(t, action.Id, toggle.Key, null));
                return;
            }

            var number = (ActionField<double>)current;
            reading = FieldText.Reading(number);
            exact = () => model.EditNumber(t, action, number, Name(domain));
            if (number.Own.HasValue)
                restore = () => model.Send(new SetAction<double>(t, action.Id, number.Key, null));
            if ((number.Own ?? number.Effective) is not { } value) return;

            Action? Step(double delta)
            {
                // Only gain uses one decimal; pitch and interval keep their own precision.
                double n = Math.Round(Math.Max(0, value + delta), 12);
                if (number.Key == SettingsField.Volume) n = FieldText.RoundLevel(n);
                if (n == value || number.Key == SettingsField.Pitch && n == 0) return null;
                return () => model.Send(new SetAction<double>(t, action.Id, number.Key, n));
            }
            down = Step(-0.1);
            up = Step(0.1);
        }

        // An unbounded positive value has no "100%" stop. The centre notch
        // always means one unit (1× or 1 s). The printed value stays exact.
        public BindingReadResult<float> Read(BindingSlot<float> slot) =>
            BindingReadResult<float>.Success(field is ActionField<double> { Effective: { } n }
                ? (float)(n / (1 + n)) : 0);

        public BindingReadResult<string> Read(BindingSlot<string> slot) =>
            BindingReadResult<string>.Success(slot.Index switch
            {
                0 => label,
                1 => T(field is ActionField<bool> ? "US.B.FieldInherit"
                    : restore == null ? "US.Ice.Inherited" : "US.Tuning.RestoreInherit"),
                2 => reading, 3 => exact == null ? On(false) : "−", 4 => exact == null ? On(true) : "+",
                5 => edit ?? "",
                6 when edit != null && field != null => NumericHint(field.Key),
                7 => T("US.Panel.Apply"),
                _ => ""
            });

        public BindingReadResult<bool> Read(BindingSlot<bool> slot) =>
            BindingReadResult<bool>.Success(slot.Index switch
            {
                0 => restore != null, 1 => restore == null, 2 => exact != null,
                3 => down != null, 4 => down == null, 5 => up != null, 6 => up == null,
                7 => field is ActionField<bool>,
                // The selected segment is intent. The field caption shows its result.
                8 => field is ActionField<bool> { Own: false },
                9 => field is ActionField<bool> { Own: true },
                10 => edit == null && field is ActionField<double> { Effective: not null },
                11 => edit != null, 12 => edit == null,
                13 => retry,
                _ => false
            });

        public BindingReadResult<BindingTextReadback> ReadText(BindingSlot<string> slot) =>
            BindingReadResult<BindingTextReadback>.Success(new(edit ?? "", CurrentStamp,
                edit == null ? null : model.valueOperation));

        public BindingProviderOutcome Request(in BindingTextWriteRequest request)
        {
            if (edit == null || model.stopped || model.screen != Screen.Voices || model.dialog != null ||
                request.Field.Node.Key != "dialValue" ||
                model.editing != key || request.ExpectedRevision != stamp ||
                !ReferenceEquals(model.mixer.GetValueOrDefault(key), this)) return BindingProviderOutcome.Rejected;
            return model.WriteNumber(request);
        }

        public BindingProviderOutcome Request(in BindingInvocation invocation)
        {
            if (model.screen != Screen.Voices || model.stopped || model.dialog != null || invocation.ReadView?.Stamp != CurrentStamp ||
                !ReferenceEquals(model.mixer.GetValueOrDefault(key), this)) return BindingProviderOutcome.Rejected;
            if (invocation.Action.Index == 4) return model.ApplyInline(key, edit);
            var write = invocation.Action.Index switch { 0 => down, 1 => up, 2 => exact, 3 => restore, _ => null };
            return write == null ? BindingProviderOutcome.Rejected : model.Run(write);
        }
    }
}
