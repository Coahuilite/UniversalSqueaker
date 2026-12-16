namespace UniversalSqueaker.UI.Icespar;

internal sealed partial class SettingsModel
{
    private bool profile;
    private bool enteredFromPacks;
    private string actionId = "";
    private SettingsField selectedField;
    private bool advanced;

    private void TuningPage()
    {
        bool actions = screen is Screen.Targets or Screen.Actions or Screen.Fields or Screen.FieldChoices or Screen.Sources;
        bool fallback = screen is Screen.FallbackTargets or Screen.CreateTargets or Screen.TableSources
            or Screen.CreateSources or Screen.Fallback or Screen.Sounds;
        Tabs(actions ? 0 : fallback ? 1 : 2,
            T("US.Panel.Actions"), () => Navigate(target == null ? Screen.Targets : Screen.Actions),
            T("US.UI.Nav.Fallback"), OpenFallback,
            T("US.UI.Nav.Presets"), () => Navigate(target == null ? Screen.PresetTargets : Screen.Presets));
        if (fallback) { FallbackPage(); return; }
        if (screen is Screen.Targets or Screen.PresetTargets || target == null || Domain == null) { Targets(); return; }

        var d = Domain;
        var exact = d.Target;
        var t = profile && screen != Screen.Presets ? new SettingsTarget(exact.Kind, "") : exact;
        var behavior = queries.Behavior(t);
        string title = t.DefName == "" ? T("US.Panel.ClassDefaults") + "  ·  " + Kind(t.Kind) : Name(d);
        // Keep the subject and the scope fixed while actions and fields scroll underneath.
        // The full address still accompanies the editor, not a shortened display string.
        flags[Flag.ShowSubject] = true;
        string subject = t.DefName == "" ? title : d.Label;
        string scope = t.DefName == "" ? T("US.Ice.DefaultScope")
            : Kind(t.Kind) + (d.Label == Id(t) ? "" : "  ·  " + Id(t));
        if (screen is Screen.Fields or Screen.FieldChoices)
        {
            var current = behavior.Actions.FirstOrDefault(a => a.Id == actionId);
            scope = (current?.Label ?? actionId) + (screen == Screen.FieldChoices
                ? "  ·  " + FieldText.Label(selectedField) : "") + "   /   " + scope;
        }
        captions[Caption.Subject] = FieldText.Excerpt(subject, 325, t.Child);
        captions[Caption.Scope] = FieldText.Excerpt(scope, 385, "");
        switch (screen)
        {
            case Screen.FieldChoices:
            case Screen.Fields: Fields(t, title, behavior); break;
            case Screen.Sources: Sources(d, behavior); break;
            case Screen.Presets: Presets(d, behavior); break;
            default: Actions(t, title, behavior); break;
        }
    }

    private void Targets()
    {
        bool preset = screen is Screen.Presets or Screen.PresetTargets;
        Heading(T("US.Panel.PickTarget"), () => Navigate(Screen.Voices), search: true);
        foreach (var d in state.Domains)
        {
            if (d.Packs.Count == 0 && !d.Editable && state.Readable && string.IsNullOrWhiteSpace(Query)) continue;
            if (!Matches(Name(d))) continue;
            items.Add(new(Address(d.Target), Name(d), d.Status, T("US.Panel.Choose"),
                () => SelectTarget(d.Target, preset ? Screen.Presets : Screen.Actions)));
        }
    }

    private void SelectTarget(SettingsTarget selection, Screen next = Screen.Actions)
    {
        enteredFromPacks = screen == Screen.Voices;
        if (target != selection)
        {
            foreach (var part in new[] { Screen.Actions, Screen.Fields, Screen.Presets, Screen.Sources })
                searches.Remove(part);
            target = selection;
        }
        profile = false;
        Navigate(next);
    }

    private void Actions(SettingsTarget t, string title, SettingsBehavior behavior)
    {
        Heading(title, () => Navigate(enteredFromPacks ? Screen.Voices : Screen.Targets),
            search: behavior.Actions.Count > 5 || Query.Length > 0);
        items.Add(new("target", T(profile ? "US.Panel.ClassDefaults" : "US.Ice.Target"),
            T(profile ? "US.Native.DefaultsNote" : "US.Ice.TargetNote"),
            T(profile ? "US.Panel.ThisTarget" : "US.Panel.ClassDefaults"), () =>
            {
                profile = !profile;
                Search("");
            }));
        if (behavior.Status.Length > 0) items.Add(new("status", behavior.Status));
        foreach (var action in behavior.Actions.OrderByDescending(a => a.Id == CoreActions.Select))
        {
            if (!Matches(action.Label, action.Id)) continue;
            var enabled = action.Fields.OfType<ActionField<bool>>().FirstOrDefault(f => f.Key == SettingsField.Enabled);
            string detail = action.Status.Length == 0 ? action.Id : action.Status;
            if (enabled?.Effective != null && enabled.Source.Length > 0 && action.Status.Length == 0 && Query.Length == 0)
                detail = FieldText.Source(enabled.Source);
            if (action.Fields.OfType<ActionField<double>>().FirstOrDefault(f => f.Key == SettingsField.Volume)
                is { Effective: 0d } muted)
                detail = FieldText.Reading(muted) + "   ·   " + detail;
            if (enabled?.Effective != null)
                detail = On(enabled.Effective.Value) + (detail.Length > 0 ? "   ·   " + detail : "");
            items.Add(new(Address(t) + "/" + action.Id, action.Label, detail, T("US.Panel.Edit"), () =>
            {
                actionId = action.Id;
                advanced = false;
                Navigate(Screen.Fields);
            }));
        }
        if (!profile && (behavior.CanChangeSource || behavior.SourceId != null))
            items.Add(new("sources", T("US.UI.SourceStatus"), behavior.SourceId ?? T("US.UI.SourceInherit"),
                T("US.B.Source"), () => Navigate(Screen.Sources)));
    }

    private void Fields(SettingsTarget t, string title, SettingsBehavior behavior)
    {
        var action = behavior.Actions.FirstOrDefault(a => a.Id == actionId);
        Heading((action?.Label ?? actionId) + "   /   " + title, () => Navigate(Screen.Actions));
        if (action == null) return;
        if (screen == Screen.FieldChoices)
        {
            Heading(action.Label + "  ·  " + FieldText.Label(selectedField) + "   /   " + title, () => Navigate(Screen.Fields));
            var choice = action.Fields.FirstOrDefault(f => f.Key == selectedField);
            if (choice != null) AddField(t, action, choice, title);
            return;
        }
        static bool Extra(ActionField f) => f.Key is SettingsField.MoodEnabled or SettingsField.AgeEnabled
            or SettingsField.TalkingEnabled;
        foreach (var field in action.Fields.Where(f => Extra(f) == advanced)) AddField(t, action, field, title);
        if (action.Fields.Any(Extra))
        {
            items.Add(new("more", T("US.Panel.Modulation"), "", T(advanced ? "US.Panel.Less" : "US.Panel.More"),
                () => advanced = !advanced));
        }
        if (state.Readable && (t.DefName == "" || Domain?.Editable == true))
            Offer("reset", T("US.Ice.ActionOverrides"), T("US.Panel.ResetActionNote"),
                action.Label + "  ·  " + title, T("US.Panel.ResetActionNote"), new ResetAction(t, action.Id));
    }

    private void Sources(SettingsDomain d, SettingsBehavior behavior)
    {
        Heading(Name(d), () => Navigate(Screen.Actions), search: true);
        bool editable = behavior.CanChangeSource && state.Readable;
        void Source(string? id, string label)
        {
            bool active = behavior.SourceId == id;
            Option("source:" + id, label, id ?? "", active,
                editable ? () => Send(new SetSource(d.Target, id)) : null);
        }
        Source(null, T("US.UI.SourceInherit"));
        foreach (var source in behavior.Sources)
            if (Matches(source.Label, source.Key)) Source(source.Key, source.Label);
    }

    private void Presets(SettingsDomain d, SettingsBehavior behavior)
    {
        Heading(Name(d), () => Navigate(enteredFromPacks ? Screen.Voices : Screen.PresetTargets), search: true);
        if (behavior.Presets.Count == 0) items.Add(new("no-presets", T("US.Panel.NoPresets")));
        foreach (var preset in behavior.Presets)
        {
            if (!Matches(preset.Label, preset.Key)) continue;
            if (d.Editable)
                Offer("preset:" + preset.Key, preset.Label, preset.Key, preset.Label + "   →   " + d.Label,
                    Name(d) + "\n\n" + T("US.Panel.ImportNote"), new ImportPreset(d.Target, preset.Key));
            else items.Add(new("preset:" + preset.Key, preset.Label, preset.Key));
        }
    }
}
