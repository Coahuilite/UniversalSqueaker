using Icespar.Core.Contracts;
using Icespar.RimWorld.Api;

namespace UniversalSqueaker.UI.Icespar;

internal sealed partial class SettingsModel
{
    private enum Impact { Normal, Review, Destructive }

    private sealed record Dialog(string Title, string Detail, string Accept = "", Func<bool>? Confirm = null,
        Impact Tone = Impact.Normal);
    private Dialog? dialog;
    private readonly NumberEditor numbers = new();
    private string? editing;
    internal SettingsDraft? Draft => numbers.Draft;
    private string? TextFor(string key) => editing == key && Draft is { } draft
        ? NumberEditor.FieldTextOf(draft, key == "limit") : null;

    private string DraftText(string text) => numbers.WithField(text, editing == "limit");

    internal IUiWindowHandle? Window { get; set; }

    // Keep the field mounted through the SDK readback. Only this edit's acknowledged
    // blur/Enter may save it when there is no following action (e.g. a blank click).
    private void FinishNumericWrite()
    {
        if (stopped || editing == null || valueOperation == null ||
            Draft is not { RequiresDecision: false } || Window == null) return;
        foreach (var field in Window.GetEdits())
        {
            if (field.OperationId != valueOperation || !OwnsField(field.Key) || field.IsDirty ||
                field.Pending != null || HasFault(field) || field.Committed != TextFor(editing)) continue;
            Run(() => ResolveEdit(), keepEdit: true);
            return;
        }
    }

    private static bool HasFault(WindowEdit edit) => edit.Conflict || edit.PendingUnknown ||
        !string.IsNullOrEmpty(edit.WriteFailure) || !string.IsNullOrEmpty(edit.BindingFault) ||
        !string.IsNullOrEmpty(edit.Error);

    private bool OwnsField(UiEditKey key) => key.Node.Key switch
    {
        "levelEntry" => editing == "level" && key.Source == RootId && key.WritePort == "SetValue",
        "dialValue" => editing != null && key.Node.ItemKey == editing && key.WritePort == "SetEdit" &&
            mixer.TryGetValue(editing, out var dial) && key.Source == dial.CurrentStamp.Source,
        "rowValue" => editing != null && key.Node.ItemKey == editing && key.WritePort == "SetEdit" &&
            rows.TryGetValue(editing, out var row) && key.Source == row.CurrentStamp.Source,
        _ => false
    };

    internal bool CancelInner(WindowCloseRequest request)
    {
        if (dialog != null) Dismiss();
        else if (request.Origin == WindowCloseOrigin.Escape && Draft != null)
        {
            if (EditsSettled(request) && numbers.CanCancelOnEscape) CancelEdit();
        }
        else return false;
        Rebuild();
        return true;
    }

    private bool EditsSettled(WindowCloseRequest request)
    {
        // The SDK owns live text and operation IDs. A pending close may
        // outlast a readback; only the same field and text can settle it.
        var live = request.Window.GetEdits();
        foreach (var edit in request.Edits.Concat(live).Distinct())
        {
            if (edit.Key.WritePort == "SetQuery") continue;
            bool fault = HasFault(edit);
            if (!fault && edit.Pending == null && !edit.IsDirty) continue;
            if (!fault && valueOperation != null && live.Any(now => now.Key == edit.Key &&
                now.Pending == null && !now.IsDirty && now.OperationId == valueOperation &&
                now.Committed == edit.Draft && now.Committed == (editing == null ? null : TextFor(editing)))) continue;
            // The title bar is not a blur. The normal save-on-close path may take
            // the original field only if it is still mounted, settled and not composing.
            if (request.Origin == WindowCloseOrigin.TitleBar && Draft is { RequiresDecision: false } &&
                edit.IsDirty && !fault && edit.Pending == null && OwnsField(edit.Key) &&
                request.Edits.Contains(edit) && live.Contains(edit) &&
                request.Window.Input(edit.Key.Node.Key, edit.Key.Node.ItemKey).Snapshot()?.Text == edit.Draft)
            {
                numbers.Write(DraftText(edit.Draft));
                continue;
            }
            receipt = T("US.Ice.CheckEdit");
            numbers.Review(receipt, OwnsField(edit.Key) && edit.IsDirty ? DraftText(edit.Draft) : null);
            return false;
        }
        return true;
    }

    internal bool PrepareEdits(WindowCloseRequest request, SettingsClose intent, bool transfer)
    {
        if (!EditsSettled(request)) return false;
        // A rejected field can still move to the native recovery editor.
        if (!ResolveEdit()) return transfer;
        // A second X after a failed close is not a retry instruction.
        return transfer || intent != SettingsClose.Save || closeFailure == null || !queries.Read().HasPendingEdits;
    }

    internal void SaveFailed(string reason) => closeFailure = T("US.Basic.CloseFailed") + ": " + reason;

    internal void Resume(string? reason)
    {
        if (Fault != null) return;
        stopped = false;
        state = queries.Read();
        if (reason == "EditsChanged")
        {
            receipt = T("US.Ice.CheckEdit");
            numbers.Review(receipt);
        }
        else if (!string.IsNullOrEmpty(reason) && reason != "Denied")
            receipt = T("US.Panel.Rejected") + "  " + reason;
        Rebuild();
    }

    private void DrawDialog(Dialog current)
    {
        captions[Caption.Prompt] = current.Title;
        captions[Caption.Description] = current.Detail;
        flags[Flag.Message] = current.Confirm == null;
        if (current.Confirm != null)
        {
            // In a destructive decision the primary action is to keep the current settings.
            flags[Flag.Confirmation] = true;
            flags[Flag.QuietCancel] = current.Tone != Impact.Destructive;
            flags[Flag.AcceptPrimary] = current.Tone == Impact.Normal;
            flags[Flag.AcceptReview] = current.Tone == Impact.Review;
            flags[Flag.AcceptDanger] = current.Tone == Impact.Destructive;
        }
        Button(Click.Cancel, T(current.Confirm == null ? "US.UI.Back" : "US.Common.Cancel"), Dismiss);
        if (current.Confirm != null)
            Button(Click.Accept, current.Accept, () =>
            {
                if (current.Confirm() && ReferenceEquals(dialog, current)) Dismiss();
            });
    }

    private void Dismiss() => dialog = null;

    // Choose the wording and emphasis from the operation, not its translated caption.
    // The entry previews the consequence; only the named final action writes anything.
    private void Offer(string key, string label, string detail, string title, string message, SettingsCommand command)
    {
        var (entry, confirm, tone) = command switch
        {
            ChangeFallback { Operation: FallbackOperation.Create } =>
                ("US.VF1.Create", "US.VF1.Create", Impact.Normal),
            ChangeFallback { Operation: FallbackOperation.Delete } =>
                ("US.VF1.Delete", "US.Ice.DeleteTable", Impact.Destructive),
            ChangeFallback { Operation: FallbackOperation.Restore } =>
                ("US.VF1.RestoreDefault", "US.Ice.ResetTable", Impact.Destructive),
            ImportPreset => ("US.Panel.Import", "US.Ice.ImportPreset", Impact.Review),
            ResetAction => ("US.Ice.Clear", "US.Ice.ClearAction", Impact.Destructive),
            ResetSettings reset => ("US.Ice.Reset", "US.Ice.Reset." + reset.Area, Impact.Destructive),
            _ => throw new ArgumentOutOfRangeException(nameof(command))
        };
        items.Add(new(key, label, detail, T(entry) + "…", Writable(() =>
            dialog = new(title, message, T(confirm), () => Send(command), Tone: tone)), Tone: tone));
    }

    private void Option(string key, string name, string detail, bool active, Action? select) =>
        items.Add(new(key, name, detail, T(active ? "US.B.Selected" : "US.Panel.Choose"),
            active ? null : select, Indicator: active));

    private void Edit(string key, SettingsCommand command, string label)
    {
        editing = key;
        valueOperation = null;
        numbers.Begin(command, label);
    }

    private void CancelEdit()
    {
        numbers.Cancel();
        editing = null;
        valueOperation = null;
        receipt = "";
    }

    private bool ResolveEdit(bool explicitApply = false)
    {
        if (Draft == null) return true;
        if (!numbers.Resolve(submit, explicitApply)) return false;
        CancelEdit();
        state = queries.Read();
        return true;
    }

    private BindingProviderOutcome ApplyInline(string key, string? displayed) =>
        displayed == null || key != editing || displayed != TextFor(key)
            ? BindingProviderOutcome.Rejected
            : Run(() => ResolveEdit(explicitApply: true), keepEdit: true);

    private void BindEdit(SettingsDraft edit)
    {
        flags[Flag.HasInput] = edit.RequiresDecision;
        flags[Flag.RetryLevel] = edit.RequiresDecision && editing == "level";
        flags[Flag.EditVolume] = editing == "level";
        flags[Flag.ShowLevel] = editing != "level";
        captions[Caption.Value] = edit.Text;
        captions[Caption.Status] = edit.Error.Length != 0 ? (edit.Original is SetDistanceRange &&
            edit.Error == T("US.Panel.RangeNote") ? T("US.Ice.RangeLimits") : edit.Error)
            : edit.RequiresDecision ? T("US.Panel.ReviewField") : edit.Label;
        Button(Click.Cancel, T("US.Common.Cancel"), CancelEdit);
        Button(Click.Accept, T("US.Panel.Apply"), () => ResolveEdit(explicitApply: true));
    }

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
            Option("choice:" + field.Key + ":" + next, name, active ? detail : "", active, Writable(() =>
            {
                if (Send(new SetAction<TValue>(t, action.Id, field.Key, next))) Navigate(Screen.Fields);
            }));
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
        string key = FieldKey(t, action, field);
        if (editing == key) detail = NumericHint(field.Key);
        items.Add(new(key,
            label, detail, T("US.Panel.Edit"), enabled ? edit : null,
            T(canInherit ? "US.Tuning.RestoreInherit" : "US.Panel.Effective"),
            canInherit ? () => Send(new SetAction<TValue>(t, action.Id, field.Key, null)) : null,
            Dial: new(icon, FieldText.Reading(field))));
    }

    private static string NumericHint(SettingsField field) => T("US.Ice.Hint." + field);

    private static string Detail<TValue>(ActionField<TValue> field) where TValue : struct =>
        T("US.Panel.Effective") + "  " + FieldText.Reading(field)
        + (field.Source.Length == 0 ? "" : "   ·   " + FieldText.Source(field.Source));

    private void AddField(SettingsTarget t, SettingsAction action, ActionField field, string context)
    {
        string label = FieldText.Label(field.Key);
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
                AddField(t, action, ticks, label, () =>
                    Edit(FieldKey(t, action, ticks), new SetAction<long>(t, action.Id, ticks.Key, ticks.Own),
                        EditLabel(context, action, ticks)));
                break;
            case ActionField<double> number:
                AddField(t, action, number, label, () => EditNumber(t, action, number, context));
                break;
        }
    }

    private static string FieldKey(SettingsTarget t, SettingsAction action, ActionField field) =>
        Address(t) + "/" + action.Id + "/" + field.Key;

    private static string EditLabel(string context, SettingsAction action, ActionField field) =>
        FieldText.Label(field.Key) + " · " + action.Label + " · " + context;

    private void EditNumber(SettingsTarget target, SettingsAction action, ActionField<double> field, string context)
        => Edit(FieldKey(target, action, field), new SetAction<double>(target, action.Id, field.Key, field.Own),
            EditLabel(context, action, field));
}
