namespace UniversalSqueaker.UI.Icespar;

internal sealed partial class SettingsModel
{
    private SettingsTable? table;
    private string fallbackAction = "";
    private sealed class RaceFilter
    {
        internal string? SourceId;
        internal bool? Assigned;
    }
    private readonly RaceFilter existingTables = new(), newTables = new();
    private RaceFilter TableFilter => screen is Screen.CreateTargets or Screen.CreateSources ? newTables : existingTables;

    private static string SourceId(SettingsTable race) => race.PackageId.Length > 0 ? race.PackageId : race.Source;
    private static string SourceName(SettingsTable race) => race.Source.Length > 0 ? race.Source
        : race.PackageId.Length > 0 ? race.PackageId : T("US.Panel.UnknownSource");

    // Use the race definition's source, not the pack author or the table's origin.
    // The picker has its own query and scroll position, independent of its caller.
    private void ChooseTableSource()
    {
        bool creating = screen == Screen.CreateSources;
        var filter = TableFilter;
        void Back() => Navigate(creating ? Screen.CreateTargets : Screen.FallbackTargets);
        void Choose(string? id)
        {
            filter.SourceId = id;
            Back();
        }
        Heading(T("US.Panel.TableSource"), Back, search: true);
        Option("all-sources", T("US.Panel.AllSources"), "", filter.SourceId == null, () => Choose(null));
        var sources = queries.FallbackTargets().Where(t => t.Exists != creating)
            .GroupBy(SourceId, StringComparer.Ordinal).OrderBy(g => SourceName(g.First()), StringComparer.CurrentCulture);
        foreach (var group in sources)
        {
            string name = SourceName(group.First());
            if (!Matches(name, group.Key)) continue;
            Option("source:" + group.Key, FieldText.Excerpt(name, 250, Query) + "  ·  " + group.Count(),
                FieldText.Excerpt(group.Key, 290, Query), filter.SourceId == group.Key, () => Choose(group.Key));
        }
        if (items.Count == 1 && Query.Length > 0) items.Add(new("no-sources", T("US.B.NoResults")));
    }

    private void TableDirectory()
    {
        bool creating = screen == Screen.CreateTargets;
        var targets = queries.FallbackTargets().Where(t => t.Exists != creating).ToArray();
        bool any = targets.Length != 0;
        Heading(T(creating ? "US.Panel.NewTable" : "US.UI.Fallback"),
            creating ? () => Navigate(Screen.FallbackTargets) : null, search: any || Query.Length > 0);
        if (!creating && (state.Readable || !any))
            items.Add(new("create-table", T(any ? "US.Panel.NewTable" : "US.Panel.NoTables"),
                T("US.Panel.TableRestart"), T(any ? "US.Panel.Choose" : "US.VF1.Create"),
                Writable(() => Navigate(Screen.CreateTargets))));

        var filter = TableFilter;
        flags[Flag.FiltersOpen] = flags[Flag.ShowAssigned] = flags[Flag.ShowUnassigned] = flags[Flag.ShowTableSource] = any;
        flags[Flag.HasTableSource] = filter.SourceId != null;
        string Title(string key, bool assigned) => T(key) + (filter.Assigned == assigned ? "  ×" : "");
        Button(Click.Only, Title("US.Panel.Assigned", true),
            () => filter.Assigned = filter.Assigned == true ? null : true);
        Button(Click.Unassigned, Title("US.Native.Unassigned", false),
            () => filter.Assigned = filter.Assigned == false ? null : false);
        string source = filter.SourceId == null ? T("US.Panel.TableSource")
            : targets.FirstOrDefault(t => SourceId(t) == filter.SourceId) is { } selected
                ? SourceName(selected) : filter.SourceId;
        Button(Click.TableSource, FieldText.Excerpt(source, 122, "") + "  ›",
            () => Navigate(creating ? Screen.CreateSources : Screen.TableSources));
        Button(Click.ClearSource, "×", () => filter.SourceId = null);

        // A child assignment must not make the race-wide setting look assigned.
        var assigned = state.Domains.Where(d => d.Target.Kind == SettingsKind.Pawn && d.Target.Child.Length == 0
                && d.Packs.Any(p => p.Available && p.Selected))
            .Select(d => d.Target.DefName).ToHashSet(StringComparer.Ordinal);
        int before = items.Count;
        foreach (var candidate in targets.OrderByDescending(t => t.Key == target?.DefName && target?.Kind == SettingsKind.Pawn))
        {
            bool hasPack = assigned.Contains(candidate.Key);
            if (filter.SourceId != null && filter.SourceId != SourceId(candidate)
                || filter.Assigned.HasValue && filter.Assigned.Value != hasPack
                || !Matches(candidate.Key, candidate.Label, candidate.PackageId, candidate.Source)) continue;
            var detail = (candidate.Label == candidate.Key ? "" : candidate.Key + "  ·  ") + SourceName(candidate);
            items.Add(new("race:" + candidate.Key, FieldText.Excerpt(candidate.Label, 245, Query),
                T(hasPack ? "US.Panel.Assigned" : "US.Native.Unassigned") + "  ·  " + FieldText.Excerpt(detail, 210, Query),
                T("US.Panel.Choose"), () => ShowTable(candidate)));
        }
        if (items.Count == before && (creating || any)) items.Add(new("no-races", T("US.Panel.NoRaces")));
    }

    private void OpenFallback()
    {
        // Only follow an explicit race edit, never a stale selection from a list
        // or a class default. Opening the editor does not create a table.
        if (screen is Screen.Actions or Screen.Fields or Screen.FieldChoices or Screen.Sources or Screen.Presets
            && (!profile || screen == Screen.Presets) && target is { Kind: SettingsKind.Pawn } subject
            && queries.FallbackTargets().FirstOrDefault(t => t.Key == subject.DefName) is { } race)
            ShowTable(race);
        else Navigate(Screen.FallbackTargets);
    }

    private void ShowTable(SettingsTable candidate)
    {
        bool changed = table?.Key != candidate.Key;
        table = candidate;
        Navigate(Screen.Fallback);
        if (changed) Search("");
    }

    private void FallbackPage()
    {
        if (screen is Screen.TableSources or Screen.CreateSources)
        {
            ChooseTableSource();
            return;
        }
        if (screen is Screen.FallbackTargets or Screen.CreateTargets || table == null)
        {
            TableDirectory();
            return;
        }

        var root = new SettingsTarget(SettingsKind.Pawn, table.Key);
        var data = queries.Fallback(root);
        bool editable = state.Readable && data.Editable;
        string heading = table.Label == table.Key ? table.Label : table.Label + "  ·  " + table.Key;
        if (screen == Screen.Sounds)
        {
            SoundChoices(root, heading, data, editable);
            return;
        }
        Heading(heading, () => Navigate(data.Exists ? Screen.FallbackTargets : Screen.CreateTargets), search: data.Exists);
        if (data.Status.Length != 0) items.Add(new("table-status", T("US.Panel.TableStatus"), data.Status));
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
            Option(key, label, sound == label ? "" : sound ?? "", active, () =>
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
