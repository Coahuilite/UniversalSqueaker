using Verse;

namespace UniversalSqueaker.UI.Icespar;

internal sealed partial class SettingsModel
{
    private enum Screen
    {
        Voices, Targets, Actions, Fields, FieldChoices, Sources, Output, FallbackTargets, CreateTargets,
        TableSources, CreateSources, Fallback, Sounds,
        PresetTargets, Presets, Entries, Diagnostics, Restore
    }

    private readonly IUsSettingsQueries queries;
    private readonly Func<SettingsCommand, SettingsResult> submit;
    private readonly Action<SettingsClose, bool> close;
    private readonly Action resetWindow;
    private string? closeFailure;
    private readonly RadioArt art;
    private readonly Assignments assignments = new();
    private readonly Dictionary<Screen, string> searches = new();
    private SettingsSnapshot state;
    internal bool MoveWholeWindow => state.Output.MoveWholeWindow;
    private Screen screen, tuning = Screen.Targets, system = Screen.Entries;
    private SettingsTarget? target;
    private string receipt = "";
    private bool tall, wide;
    private int contentWidth = 984;
    private string Query => searches.GetValueOrDefault(screen, "");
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

    internal SettingsModel(IUsSettingsQueries queries, Func<SettingsCommand, SettingsResult> submit, RadioArt art,
        Action<SettingsClose, bool> close, Action resetWindow)
    {
        this.queries = queries;
        this.submit = submit;
        this.art = art;
        this.close = close;
        this.resetWindow = resetWindow;
        rateSlot = RowSchemas["Rows"].ResolveRead<float>("Rate");
        modeSlot = RowSchemas["Rows"].ResolveRead<float>("PlaybackMode");
        state = queries.Read();
        Rebuild();
    }

    internal void Fit(float width, float height)
    {
        bool roomForLogo = height >= 540;
        bool roomForRail = width >= 940;
        if (roomForLogo == tall && roomForRail == wide && contentWidth == (int)width) return;
        contentWidth = (int)width;
        tall = roomForLogo;
        wide = roomForRail;
        if (screen is Screen.Voices or Screen.Diagnostics && dialog == null) Rebuild(statusOnly: true);
        else { Arrange(); revision++; }
    }

    private void Arrange()
    {
        // In compact windows the inspector replaces the list, never the navigation.
        bool mixingHere = screen == Screen.Voices && dialog == null && mixer.Count > 0;
        flags[Flag.ShowStation] = tall;
        flags[Flag.ShowWork] = wide || !mixingHere;
        flags[Flag.CompactMix] = !wide && mixingHere;
        flags[Flag.ShowMixer] = mixingHere;
        flags[Flag.ShowHeading] = !mixingHere && !flags.GetValueOrDefault(Flag.ShowSubject);
        flags[Flag.Summary] = tall && screen == Screen.Voices && !mixingHere && dialog == null;
    }

    internal void Refresh()
    {
        FinishNumericWrite();
        var next = queries.Read();
        if (next == state) return;
        // Replacing the footer on a timer invalidates a drag between press and release.
        // Keep the last success on screen until the next rebuild, but only if it expired alone.
        if (state.Save == SettingsSave.Saved && next.Save == SettingsSave.Idle &&
            (next with { Save = SettingsSave.Saved }) == state)
        {
            state = next;
            return;
        }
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

    internal void AcknowledgeReset(bool applied)
    {
        if (Draft != null || state.PublicationPending) return;
        receipt = T(applied ? "US.Ice.BoundsRestored" : "US.Ice.BoundsQueued");
        Rebuild(statusOnly: true);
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
        if (screen == Screen.Voices)
        {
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
        flags[Flag.ShowRail] = true;
        flags[Flag.Searchable] = false;
        flags[Flag.HasInput] = false;
        Button(Click.ResetWindow, T("US.Ice.ResetBounds"), resetWindow);
        if (!state.HasPendingEdits) closeFailure = null;
        bool failed = state.Save == SettingsSave.Failed;
        flags[Flag.CanRetry] = dialog == null && Draft == null && (failed || closeFailure != null) && state.Readable;
        if (flags[Flag.CanRetry])
        {
            Button(Click.Retry, T("US.UI.Retry"), () =>
            {
                if (closeFailure == null) Send(new RetrySave());
                else close(SettingsClose.Retry, false);
            });
            if (state.HasPendingEdits)
            {
                flags[Flag.CanDiscard] = true;
                Button(Click.Discard, T("US.Ice.Discard"), () =>
                    dialog = new(T("US.Ice.DiscardTitle"), T("US.Basic.DiscardWarning"),
                        T("US.Ice.DiscardClose"), () => { close(SettingsClose.Discard, false); return true; },
                        Impact.Destructive));
            }
        }
        string save = state.Save == SettingsSave.Idle ? "" : T("US.Footer.SaveStatus." + state.Save);
        if (state.PublicationPending) save += "  " + T("US.Panel.Applying");
        string note = !state.Readable ? T("US.Basic.ReadOnly") : closeFailure ?? (failed ? state.Failure : receipt);
        if (save.Length == 0 && note.Length == 0 && dialog == null)
            note = T(screen == Screen.Diagnostics ? "US.Session.Hint" : "US.Native.Autosave");
        captions[Caption.Status] = (save + "   " + note).Trim();
        // Keep output state separate from transient receipts, even with the rail hidden.
        string badge = FieldText.OutputLabel(state.Output.Status);
        flags[Flag.ShowOutputBadge] = badge.Length != 0;
        if (badge.Length != 0) captions[Caption.OutputBadge] = "US · " + badge;
        if (dialog != null)
        {
            LeaveList();
            DrawDialog(dialog);
            return;
        }

        bool voices = screen == Screen.Voices;
        bool sys = screen >= Screen.Entries;
        flags[Flag.OnVoices] = voices;
        flags[Flag.ShowWhy] = voices && !flags[Flag.CanRetry] && Draft == null;
        flags[Flag.OnMode] = screen == Screen.Output;
        flags[Flag.OnTuning] = !voices && !sys && screen != Screen.Output;
        flags[Flag.OnSystem] = sys;
        flags[Flag.OffVoices] = !voices;
        flags[Flag.OffMode] = !flags[Flag.OnMode];
        flags[Flag.OffTuning] = !flags[Flag.OnTuning];
        flags[Flag.OffSystem] = !sys;
        Button(Click.Voices, T("US.Panel.Packs"), () =>
        {
            mixing = null;
            Navigate(Screen.Voices);
        });
        Button(Click.Tuning, T("US.Ice.Creator"), () =>
        {
            if (voices && mixing is { } exact) SelectTarget(exact);
            else if (voices) Navigate(Screen.Targets);
            else Navigate(tuning);
        });
        Button(Click.Mode, T("US.Ice.Global"), () => Navigate(Screen.Output));
        Button(Click.System, T("US.Ice.Settings"), () => Navigate(system));
        VolumeControls();

        if (voices) Voices();
        else if (screen == Screen.Output) OutputPage();
        else if (sys) SystemPage();
        else TuningPage();

        flags[Flag.HasRows] = !voices || assignments.Rows.Count > 0;
        if (!voices && items.Count == 0) items.Add(new Item("empty", T("US.B.NoResults")));
        BindMixer();
        if (Draft is { } edit) BindEdit(edit);
        Arrange();
        if (flags[Flag.CompactMix])
        {
            LeaveList();
            return;
        }
        PublishRows(voices ? LibraryRows() : items);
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
