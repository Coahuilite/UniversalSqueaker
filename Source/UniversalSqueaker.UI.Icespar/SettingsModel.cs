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
    private readonly RadioArt art;
    private readonly Assignments assignments = new();
    private readonly Dictionary<Screen, string> searches = new();
    private readonly Dictionary<Screen, int> pages = new();
    private SettingsSnapshot state;
    private Screen screen, tuning = Screen.Targets, system = Screen.Entries;
    private SettingsTarget? target;
    private string receipt = "";
    private bool tall, wide;
    private int contentWidth = 984;
    private string Query => searches.GetValueOrDefault(screen, "");
    private int Page { get => pages.GetValueOrDefault(screen); set => pages[screen] = value; }
    private const int PageSize = 10;
    private static string T(string key) => key.Translate();
    private static string Mark(bool active, string text) => active ? "•  " + text : text;
    private static string On(bool on) => FieldText.Value(on);
    private static string Kind(SettingsKind kind) => T("US.Panel.Kind." + kind);
    private static string Id(SettingsTarget t) => FieldText.Id(t);
    private static string Address(SettingsTarget t) => t.Kind + ":" + t.DefName + ":" + t.Child;
    private static string Name(SettingsDomain d)
    {
        string id = Id(d.Target);
        return d.Label + "  ·  " + Kind(d.Target.Kind) +
            (d.Label == id ? "" : "  ·  " + id);
    }
    private SettingsDomain? Domain => state.Domains.FirstOrDefault(d => d.Target == target);
    private bool Matches(params string[] texts) =>
        Query.Length == 0 || texts.Any(t => t.Contains(Query.Trim(), StringComparison.OrdinalIgnoreCase));

    internal SettingsModel(IUsSettingsQueries queries, Func<SettingsCommand, SettingsResult> submit, RadioArt art, Action close)
    {
        this.queries = queries;
        this.submit = submit;
        this.art = art;
        this.close = close;
        state = queries.Read();
        Rebuild();
    }

    internal void Fit(float width, float height)
    {
        // Host dimensions are logical content units, not desktop pixels.
        bool roomForLogo = height >= 500;
        bool roomForRail = width >= 940;
        if (roomForLogo == tall && roomForRail == wide && contentWidth == (int)width) return;
        contentWidth = (int)width;
        tall = roomForLogo;
        wide = roomForRail;
        if (screen == Screen.Voices && dialog == null) Rebuild(statusOnly: true);
        else { Arrange(); revision++; }
    }

    private void Arrange()
    {
        bool mixingHere = flags.GetValueOrDefault(Flag.ShowMixer);
        flags[Flag.ShowStation] = tall;
        flags[Flag.ShowRail] = wide || !mixingHere;
        flags[Flag.ShowHeading] = !mixingHere;
        flags[Flag.Summary] = tall && screen == Screen.Voices && !mixingHere && dialog == null;
    }

    internal void Refresh()
    {
        var next = queries.Read();
        if (next == state) return;
        bool statusOnly = next.Readable == state.Readable && next.Output == state.Output &&
            ReferenceEquals(next.Domains, state.Domains) && ReferenceEquals(next.PawnDefinitions, state.PawnDefinitions);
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
        else if (screen is not (Screen.Voices or Screen.Output)) tuning = screen;
        queryOperation = null;
    }

    private void Search(string query)
    {
        searches[screen] = query;
        Page = 0;
        if (screen == Screen.Voices)
        {
            expanded = null;
            assignments.Change(assignments.Current with { Query = query });
        }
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
        flags[Flag.Searchable] = false;
        flags[Flag.HasInput] = false;
        Button(Click.Close, T("US.Basic.Close"), close);
        bool failed = state.Save == SettingsSave.Failed;
        flags[Flag.CanRetry] = failed && state.Readable;
        if (flags[Flag.CanRetry]) Button(Click.Retry, T("US.UI.Retry"), () => Send(new RetrySave()));
        string save = state.Save == SettingsSave.Idle ? "" : T("US.Footer.SaveStatus." + state.Save);
        if (state.PublicationPending) save += "  " + T("US.Panel.Applying");
        string note = !state.Readable ? T("US.Basic.ReadOnly") : failed ? state.Failure : receipt;
        if (save.Length == 0 && note.Length == 0 && dialog == null) note = T("US.Native.Autosave");
        captions[Caption.Status] = (save + "   " + note).Trim();
        if (dialog != null)
        {
            DrawDialog(dialog);
            return;
        }

        bool voices = screen == Screen.Voices;
        bool sys = screen >= Screen.Entries;
        flags[Flag.OnVoices] = voices;
        flags[Flag.OnMode] = screen == Screen.Output;
        flags[Flag.OnTuning] = !voices && !sys && screen != Screen.Output;
        flags[Flag.OnSystem] = sys;
        Button(Click.Voices, T("US.Panel.Packs"), () => Navigate(Screen.Voices));
        Button(Click.Tuning, T("US.B.Tuning"), () => Navigate(tuning));
        Button(Click.Mode, T("US.UI.Nav.Output"), () => { Navigate(Screen.Output); Page = 0; });
        Button(Click.System, T("US.B.System"), () => Navigate(system));
        VolumeControls();

        if (voices) Voices();
        else if (screen == Screen.Output) OutputPage();
        else if (sys) SystemPage();
        else TuningPage();

        flags[Flag.Library] = voices && assignments.Rows.Count > 0;
        flags[Flag.Records] = !voices;
        if (!voices && items.Count == 0) items.Add(new Item("empty", T("US.B.NoResults")));
        // The assignment Scroll owns one continuous list of stable pair keys.
        int entries = voices ? 0 : items.Count;
        int count = Math.Max(1, (entries + PageSize - 1) / PageSize);
        Page = Math.Clamp(Page, 0, count - 1);
        flags[Flag.Paged] = count > 1;
        flags[Flag.HasPrevious] = Page > 0;
        flags[Flag.HasNext] = Page + 1 < count;
        if (Page > 0) Button(Click.Previous, T("US.UI.Previous"), () => Page--);
        if (Page + 1 < count) Button(Click.Next, T("US.UI.Next"), () => Page++);
        captions[Caption.Position] = $"{Page + 1}/{count}";
        BindMixer();
        var visible = voices ? assignments.Rows.Select(LibraryItem) : items.Skip(Page * PageSize).Take(PageSize);
        PublishRows(voices && expanded != null ? WithInfo(visible) : visible);
        Arrange();
    }

    private void Button(Click key, string caption, Action clicked)
    {
        captions[Enum.Parse<Caption>(key.ToString())] = caption;
        actions[key] = clicked;
    }

    private void Tabs(int index, string first, Action selectFirst, string second, Action selectSecond,
        string? third = null, Action? selectThird = null)
    {
        flags[Flag.FirstActive] = index == 0;
        flags[Flag.SecondActive] = index == 1;
        flags[Flag.ThirdActive] = index == 2;
        Button(Click.First, first, selectFirst);
        Button(Click.Second, second, selectSecond);
        flags[Flag.HasThird] = selectThird != null;
        if (selectThird != null) Button(Click.Third, third!, selectThird);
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
        flags[Flag.HasQuery] = Query.Length > 0;
        Button(Click.Clear, T("US.UI.Clear"), () => { queryOperation = null; Search(""); });
    }

    private bool Send(SettingsCommand command)
    {
        if (!state.Readable) return false;
        var result = submit(command);
        state = queries.Read();
        if (command is RemoveMissingPack removed && result.Outcome == SettingsOutcome.Queued)
            assignments.Removed(removed, state);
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
