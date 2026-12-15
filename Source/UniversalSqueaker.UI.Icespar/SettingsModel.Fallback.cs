namespace UniversalSqueaker.UI.Icespar;

internal sealed partial class SettingsModel
{
    private SettingsTable? table;
    private string fallbackAction = "";

    private void FallbackPage()
    {
        if (screen is Screen.FallbackTargets or Screen.CreateTargets || table == null)
        {
            bool creating = screen == Screen.CreateTargets;
            Heading(T(creating ? "US.Panel.NewTable" : "US.UI.Fallback"),
                creating ? () => Navigate(Screen.FallbackTargets) : null, search: true);
            if (!creating && state.Readable)
                items.Add(new("create-table", T("US.Panel.NewTable"), T("US.Panel.TableRestart"),
                    T("US.Panel.Choose"), () => Navigate(Screen.CreateTargets)));
            foreach (var candidate in queries.FallbackTargets()
                         .OrderByDescending(item => item.Key == target?.DefName && target?.Kind == SettingsKind.Pawn))
            {
                if (candidate.Exists == creating || !Matches(candidate.Key, candidate.Label)) continue;
                items.Add(new("race:" + candidate.Key, candidate.Label, candidate.Key,
                    T("US.Panel.Choose"), () =>
                    {
                        bool changed = table?.Key != candidate.Key;
                        table = candidate;
                        Navigate(Screen.Fallback);
                        if (changed) Search("");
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
        Heading(heading, () => Navigate(data.Exists ? Screen.FallbackTargets : Screen.CreateTargets), search: data.Exists);
        if (data.Status.Length != 0) items.Add(new("table-status", data.Status));
        if (!data.Exists)
        {
            if (editable)
                Offer("create", T("US.B.NoTable"), T("US.Panel.TableRestart"), heading,
                    T("US.Panel.CreateNote"), new ChangeFallback(root, FallbackOperation.Create));
            else items.Add(new("create", T("US.B.NoTable"), T("US.Panel.TableRestart")));
            return;
        }
        foreach (var action in data.Actions)
        {
            if (!Matches(action.Id, action.Label, action.Effective ?? "")) continue;
            string origin = action.Own switch
            {
                null => T("US.Ice.Inherited"), "" => T("US.VF1.State.Unset"), _ => T("US.VF1.State.Override")
            };
            items.Add(new("fallback:" + table.Key + "/" + action.Id, action.Label,
                origin + "   ·   " + (string.IsNullOrEmpty(action.Effective) ? T("US.VF1.State.NoSound") : action.Effective),
                T("US.Panel.Change"), editable ? () =>
                {
                    bool changed = fallbackAction != action.Id;
                    fallbackAction = action.Id;
                    Navigate(Screen.Sounds);
                    if (changed) Search("");
                } : null));
        }
        if (!editable) return;
        var operation = data.Maintainer ? FallbackOperation.Restore : FallbackOperation.Delete;
        string label = T(data.Maintainer ? "US.VF1.RestoreDefault" : "US.VF1.Delete");
        string question = T(data.Maintainer ? "US.Panel.RestoreTable" : "US.VF1.DeleteQuestion");
        Offer("table-reset", label, heading, heading, question + "\n\n" + T("US.Ice.TableSave"),
            new ChangeFallback(root, operation));
    }

    private void SoundChoices(SettingsTarget root, string heading, SettingsFallback data, bool editable)
    {
        var action = data.Actions.FirstOrDefault(a => a.Id == fallbackAction);
        Heading(heading + "  /  " + action?.Label, () => Navigate(Screen.Fallback), search: true);
        if (!editable || action == null) return;
        void Add(string key, string? sound, string label)
        {
            bool active = action.Own == sound;
            Option(key, label, sound ?? "", active, () =>
            {
                if (Send(new SetFallback(root, action.Id, sound))) Navigate(Screen.Fallback);
            });
        }
        Add("inherit", null, T("US.VF1.RestoreInherit"));
        Add("silence", "", T("US.VF1.Unset"));
        foreach (var sound in data.Sounds)
            if (Matches(sound.Key, sound.Label)) Add("sound:" + sound.Key, sound.Key, sound.Label);
    }
}
