using Verse;

namespace UniversalSqueaker.UI.Icespar;

internal sealed partial class SettingsModel
{
    private enum Screen
    {
        Voices, Targets, Actions, Fields, FieldChoices, Sources, Output, FallbackTargets, Fallback, Sounds,
        PresetTargets, Presets, Entries, Diagnostics, Restore
    }

    private readonly IUsSettingsQueries queries;
    private readonly Func<SettingsCommand, SettingsResult> submit;
    private readonly Action close;
    private readonly Assignments assignments = new();
    private readonly Dictionary<Screen, string> searches = new();
    private readonly Dictionary<Screen, int> pages = new();
    private SettingsSnapshot state;
    private Screen screen, tuning = Screen.Targets, system = Screen.Entries;
    private SettingsTarget? target;
    private string receipt = "";
    private string Query => searches.GetValueOrDefault(screen, "");
    private int Page { get => pages.GetValueOrDefault(screen); set => pages[screen] = value; }
    private const int PageSize = 10;
    private static string T(string key) => key.Translate();
    private static string Mark(bool active, string text) => active ? "•  " + text : text;
    private static string On(bool on) => FieldText.Value(on);
    private static string Kind(SettingsKind kind) => T("US.Panel.Kind." + kind);
    private static string Id(SettingsTarget t) => t.DefName + (t.Child == "" ? "" : " / " + t.Child);
    private static string Address(SettingsTarget t) => t.Kind + ":" + t.DefName + ":" + t.Child;
    private static string Name(SettingsDomain d) => d.Label + "  ·  " + Kind(d.Target.Kind) + "  ·  " + Id(d.Target);
    private SettingsDomain? Domain => state.Domains.FirstOrDefault(d => d.Target == target);
    private bool Matches(params string[] texts) =>
        Query.Length == 0 || texts.Any(t => t.Contains(Query.Trim(), StringComparison.OrdinalIgnoreCase));

    internal SettingsModel(IUsSettingsQueries queries, Func<SettingsCommand, SettingsResult> submit, Action close)
    {
        this.queries = queries;
        this.submit = submit;
        this.close = close;
        state = queries.Read();
        Rebuild();
    }

    internal void Refresh()
    {
        var next = queries.Read();
        if (next == state) return;
        bool statusOnly = next.Readable == state.Readable && next.Output == state.Output &&
            ReferenceEquals(next.Domains, state.Domains);
        if (state.PublicationPending && !next.PublicationPending) receipt = "";
        state = next;
        Rebuild(statusOnly);
    }

    internal void HostFailure(string reason)
    {
        receipt = T("US.Panel.Rejected") + "  " + reason;
        Rebuild();
    }

    private void Navigate(Screen next)
    {
        screen = next;
        if (screen >= Screen.Entries) system = screen;
        else if (screen != Screen.Voices) tuning = screen;
        queryOperation = null;
    }

    private void Search(string query)
    {
        searches[screen] = query;
        Page = 0;
        if (screen == Screen.Voices) assignments.Change(assignments.Current with { Query = query });
    }

    private void Rebuild(bool statusOnly = false)
    {
        revision++;
        if (!statusOnly) commandRevision = revision;
        actions.Clear();
        flags.Clear();
        captions.Clear();
        items.Clear();
        flags[Flag.Browsing] = dialog == null;
        flags[Flag.Editing] = dialog != null;
        flags[Flag.Searchable] = false;
        flags[Flag.HasInput] = false;
        Button(Click.Close, T("US.Basic.Close"), close);
        bool failed = state.Save == SettingsSave.Failed;
        flags[Flag.CanRetry] = failed && state.Readable;
        if (flags[Flag.CanRetry]) Button(Click.Retry, T("US.UI.Retry"), () => Send(new RetrySave()));
        string save = state.Save == SettingsSave.Idle ? "" : T("US.Footer.SaveStatus." + state.Save);
        if (state.PublicationPending) save += "  " + T("US.Panel.Applying");
        string note = !state.Readable ? T("US.Basic.ReadOnly") : failed ? state.Failure : receipt;
        if (note == "" && screen == Screen.Voices && state.Output.Mode is SettingsMode.Disabled or SettingsMode.Vanilla)
            note = T("US.B.SupplyRoute." + state.Output.Mode);
        captions[Caption.Status] = (save + "   " + note).Trim();
        if (dialog != null)
        {
            DrawDialog(dialog);
            return;
        }

        bool voices = screen == Screen.Voices;
        bool sys = screen >= Screen.Entries;
        Button(Click.Voices, Mark(voices, T("US.Panel.Packs")), () => Navigate(Screen.Voices));
        Button(Click.Tuning, Mark(!voices && !sys, T("US.B.Tuning")), () => Navigate(tuning));
        Button(Click.System, Mark(sys, T("US.B.System")), () => Navigate(system));
        Button(Click.Mode, T("US.UI.Nav.Output") + " · " + FieldText.Value(state.Output.Mode)
            + "    " + state.Output.Volume.ToString("P0"), () => { Navigate(Screen.Output); Page = 0; });

        if (voices) Voices();
        else if (sys) SystemPage();
        else TuningPage();

        if (items.Count == 0) items.Add(new Item("empty", T("US.B.NoResults")));
        int count = (items.Count + PageSize - 1) / PageSize;
        Page = Math.Clamp(Page, 0, count - 1);
        flags[Flag.Paged] = count > 1;
        flags[Flag.HasPrevious] = Page > 0;
        flags[Flag.HasNext] = Page + 1 < count;
        if (Page > 0) Button(Click.Previous, T("US.UI.Previous"), () => Page--);
        if (Page + 1 < count) Button(Click.Next, T("US.UI.Next"), () => Page++);
        captions[Caption.Position] = $"{Page + 1}/{count}";
        PublishRows(items.Skip(Page * PageSize).Take(PageSize));
    }

    private void Button(Click key, string caption, Action clicked)
    {
        captions[Enum.Parse<Caption>(key.ToString())] = caption;
        actions[key] = clicked;
        if (key == Click.Fourth) flags[Flag.HasFourth] = true;
    }

    private void Heading(string label, Action? back = null, bool search = false)
    {
        captions[Caption.Heading] = label;
        flags[Flag.HasBack] = back != null;
        if (back != null) Button(Click.Back, T("US.UI.Back"), back);
        flags[Flag.Searchable] = search;
        if (!search) return;
        captions[Caption.Search] = T("US.Panel.Search");
        captions[Caption.Query] = Query;
        Button(Click.Clear, T("US.UI.Clear"), () => { queryOperation = null; Search(""); });
    }

    private void Voices()
    {
        var f = assignments.Current;
        void Filter(Assignments.Filter next)
        {
            assignments.Change(next);
            Page = 0;
        }
        Button(Click.First, Mark(!f.ByPack, T("US.B.ByObject")), () => Filter(f with { ByPack = false }));
        Button(Click.Second, Mark(f.ByPack, T("US.B.ByPack")), () => Filter(f with { ByPack = true }));
        Button(Click.Third, f.Kind is { } kind ? Kind(kind) : T("US.Panel.AllKinds"),
            () => Filter(f with { Kind = f.Kind switch
            {
                null => SettingsKind.Pawn, SettingsKind.Pawn => SettingsKind.Thing,
                SettingsKind.Thing => SettingsKind.WorldObject, _ => null
            }}));
        Button(Click.Fourth, Mark(f.SelectedOnly, T("US.Panel.SelectedOnly")), () => Filter(f with { SelectedOnly = !f.SelectedOnly }));
        assignments.Update(state.Domains);
        Heading(T(f.SelectedOnly ? "US.Panel.Retained" : "US.Panel.Assignments"), search: true);
        foreach (var row in assignments.Rows)
        {
            var d = row.Domain;
            var p = row.Pack;
            string label = f.ByPack ? p!.Label + "   →   " + d.Label : d.Label + "   →   " + (p?.Label ?? T("US.B.NoPack"));
            string detail = Kind(d.Target.Kind) + " · " + Id(d.Target) + (p == null ? "" : "   /   " + p.Key);
            if (p is { Available: false } || !d.Editable) detail = d.Status + "   ·   " + detail;
            else if (p is { HasBoundSounds: false }) detail = T("US.Panel.NoBoundEntries") + "   ·   " + detail;
            else if (p?.Author.Length > 0) detail += "   ·   " + p.Author;
            bool canEdit = p is { Available: true } && state.Readable && d.Editable;
            if (!canEdit && p != null) label += "   ·   " + On(p.Selected);
            items.Add(new("pack:" + Address(d.Target) + ":" + p?.Key, label, detail,
                T(p?.Selected == true ? "US.Panel.Assigned" : "US.Panel.Assign"),
                canEdit ? () => Send(new SetPack(d.Target, p!.Key, !p.Selected)) : null,
                T("US.Panel.Actions"), () => SelectTarget(d.Target), p?.Selected == true));
        }
        if (state.Domains.Count == 0) items.Add(new("no-packs", T("US.Panel.NoTargets")));
        else if (items.Count == 0)
            items.Add(new("no-matches", T(f.SelectedOnly ? "US.Panel.NoAssignments" : "US.Panel.NoMatches"),
                "", T("US.Panel.ClearFilters"), () =>
                {
                    queryOperation = null;
                    searches.Remove(Screen.Voices);
                    Filter(new Assignments.Filter(""));
                }));
    }

    private bool Send(SettingsCommand command)
    {
        if (!state.Readable) return false;
        var result = submit(command);
        state = queries.Read();
        string status = result.Outcome switch
        {
            SettingsOutcome.Rejected => T("US.Panel.Rejected"),
            SettingsOutcome.CommittedPending => T("US.Panel.CommittedPending"),
            SettingsOutcome.Committed => T("US.Panel.Committed"),
            _ => ""
        };
        receipt = (status + "  " + result.Detail).Trim();
        return result.Outcome != SettingsOutcome.Rejected;
    }
}
