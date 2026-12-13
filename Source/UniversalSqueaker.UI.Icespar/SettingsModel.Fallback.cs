namespace UniversalSqueaker.UI.Icespar;

internal sealed partial class SettingsModel
{
    private SettingsOption? table;
    private string fallbackAction = "";

    private void FallbackPage()
    {
        if (screen == Screen.FallbackTargets || table == null)
        {
            Heading(T("US.UI.Fallback"), search: true);
            foreach (var candidate in queries.FallbackTargets()
                         .OrderByDescending(item => item.Key == target?.DefName && target?.Kind == SettingsKind.Pawn))
            {
                if (!Matches(candidate.Key, candidate.Label)) continue;
                items.Add(new("race:" + candidate.Key, candidate.Label, candidate.Key,
                    T("US.Panel.Choose"), () =>
                    {
                        table = candidate;
                        Navigate(Screen.Fallback);
                        Search("");
                    }));
            }
            return;
        }

        var root = new SettingsTarget(SettingsKind.Pawn, table.Key);
        var data = queries.Fallback(root);
        bool editable = state.Readable && data.Editable;
        string heading = table.Label + "  ·  " + table.Key;
        if (screen == Screen.Sounds)
        {
            SoundChoices(root, heading, data, editable);
            return;
        }
        Heading(heading, () => Navigate(Screen.FallbackTargets), search: data.Exists);
        if (data.Status.Length != 0) items.Add(new("table-status", data.Status));
        if (!data.Exists)
        {
            items.Add(new("create", T("US.B.NoTable"), T("US.Panel.TableRestart"), T("US.VF1.Create"),
                editable ? () => Ask(heading, T("US.Panel.CreateNote"), new ChangeFallback(root, FallbackOperation.Create)) : null));
            return;
        }
        foreach (var action in data.Actions)
        {
            if (!Matches(action.Id, action.Label, action.Effective ?? "")) continue;
            string origin = action.Own switch
            {
                null => T("US.Tuning.RestoreInherit"), "" => T("US.VF1.State.Unset"), _ => T("US.VF1.State.Override")
            };
            items.Add(new("fallback:" + table.Key + "/" + action.Id, action.Label,
                origin + "   ·   " + (string.IsNullOrEmpty(action.Effective) ? T("US.VF1.State.NoSound") : action.Effective),
                T("US.Panel.Change"), editable ? () =>
                {
                    fallbackAction = action.Id;
                    Navigate(Screen.Sounds);
                    Search("");
                } : null));
        }
        if (!editable) return;
        var operation = data.Maintainer ? FallbackOperation.Restore : FallbackOperation.Delete;
        string label = T(data.Maintainer ? "US.VF1.RestoreDefault" : "US.VF1.Delete");
        string question = T(data.Maintainer ? "US.Panel.RestoreTable" : "US.VF1.DeleteQuestion");
        items.Add(new("table-reset", label, heading, label,
            () => Ask(heading, question, new ChangeFallback(root, operation))));
    }

    private void SoundChoices(SettingsTarget root, string heading, SettingsFallback data, bool editable)
    {
        var action = data.Actions.FirstOrDefault(a => a.Id == fallbackAction);
        Heading(heading + "  /  " + action?.Label, () => Navigate(Screen.Fallback), search: true);
        if (!editable || action == null) return;
        void Add(string key, string? sound, string label)
        {
            bool active = action.Own == sound;
            items.Add(new(key, Mark(active, label), sound ?? "", T("US.Panel.Choose"), () =>
            {
                if (active || Send(new SetFallback(root, action.Id, sound))) Navigate(Screen.Fallback);
            }, Selected: active));
        }
        Add("inherit", null, T("US.VF1.RestoreInherit"));
        Add("silence", "", T("US.VF1.Unset"));
        foreach (var sound in data.Sounds)
            if (Matches(sound.Key, sound.Label)) Add("sound:" + sound.Key, sound.Key, sound.Label);
    }
}
