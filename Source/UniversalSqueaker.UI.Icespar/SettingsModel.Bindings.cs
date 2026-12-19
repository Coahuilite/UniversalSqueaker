using Icespar.Core.Contracts;

namespace UniversalSqueaker.UI.Icespar;

// Binding slots are independently numbered by type, in the order of Icespar.Validation.json.
// Row keys, row source objects and list membership have separate lifetimes.
internal sealed partial class SettingsModel : IListBindingSource, ITextWriteSource, ISliderSource,
    IValueReader<UiImageSource>, IValueReader<float>
{
    private enum Caption
    {
        Voices, Tuning, Mode, System, Volume, Level, First, Second, Third, Filters, Kind, Only,
        Back, Heading, Subject, Scope, Count, Notice, Search, Query, Clear, EmptyTitle, Hint, Reset,
        Prompt, Description, Value, Cancel, Accept, Status, Retry, Why, ResetWindow, SearchNote,
        MixTitle, MixNote, Done, FullTuning, MixAction, Packless, Unassigned, Missing, ClearKind, Discard, OutputBadge,
        Unloaded, TableSource, ClearSource
    }
    private enum Flag
    {
        Browsing, OnVoices, OnTuning, OnMode, OnSystem, CanAdjust, FirstActive, SecondActive, ThirdActive,
        HasThird, FiltersOpen, HasNotice, HasBack, Searchable, HasQuery, HasRows,
        Empty, CanReset, Message, HasInput, Confirmation, CanRetry, ShowStation, ShowRail, ShowMixer, Summary,
        AcceptPrimary, AcceptReview, AcceptDanger, ShowHeading, ShowSubject, QuietCancel, CanShowPackless, ShowConditions, ShowAssigned,
        ShowUnassigned, ShowIssues, ShowKind, HasKind, ShowLevel, EditVolume, CanDiscard, ShowWhy, ShowOutputBadge,
        OffVoices, OffTuning, OffMode, OffSystem, ShowWork, CompactMix, ShowTableSource, HasTableSource, RetryLevel
    }
    private enum Click
    {
        Voices, Tuning, Mode, System, Level, Lower, Raise, First, Second, Third, Filters, Kind, Only,
        Back, Clear, Reset, Cancel, Accept, Retry, Why, ResetWindow, Done, FullTuning, Packless,
        Unassigned, Missing, ClearKind, Discard, Unloaded, TableSource, ClearSource
    }
    private enum Picture { Station, Packs, Faders, Speaker, Settings, Ruler, MixTarget }
    private enum Write { SetQuery, SetValue }
    private static readonly BindingSourceId RootId = new("coahuilite.universalsqueaker:settings");

    internal static readonly UiSliderScale VolumeScale = UiSliderScale.Continuous(0, 100).WithoutReadout()
        .WithCapturedDrag().WithPreviewText("level", value => FieldText.VolumeLabel(FieldText.VolumeFactor(value)));

    internal static readonly BindingSchema Schema = new(
        [.. Enum.GetNames<Caption>().Select(k => new BindingReadDeclaration(k, BindingValueType.String)),
         .. Enum.GetNames<Flag>().Select(k => new BindingReadDeclaration(k, BindingValueType.Boolean)),
         .. Enum.GetNames<Picture>().Select(k => new BindingReadDeclaration(k + "Art", BindingValueType.Image)),
         new("VolumeBar", BindingValueType.Number) { Slider = VolumeScale },
         new("Rows", BindingValueType.List), new("Dials", BindingValueType.List)],
        Enum.GetNames<Click>().Select(k => new BindingActionDeclaration("Go" + k, [])),
        Enum.GetNames<Write>().Select(k => new BindingTextWriteDeclaration(k)));

    // Translate named choices once per window, not once per process.
    internal readonly IReadOnlyDictionary<string, BindingSchema> RowSchemas =
        new Dictionary<string, BindingSchema>
        {
            ["Dials"] = MixerRow.Schema,
            ["Rows"] = new([
                new("Label", BindingValueType.String), new("Detail", BindingValueType.String),
                new("Primary", BindingValueType.String), new("Secondary", BindingValueType.String),
                new("Info", BindingValueType.String), new("Reading", BindingValueType.String), new("State", BindingValueType.String),
                new("InfoContext", BindingValueType.String), new("FoldLabel", BindingValueType.String),
                new("EditText", BindingValueType.String), new("Low", BindingValueType.String),
                new("Middle", BindingValueType.String), new("High", BindingValueType.String),
                new("InfoSwitch", BindingValueType.String),
                new("MatchNote", BindingValueType.String),
                new("ApplyLabel", BindingValueType.String),
                new("HasPrimary", BindingValueType.Boolean),
                new("HasSecondary", BindingValueType.Boolean), new("Selected", BindingValueType.Boolean),
                new("Inspecting", BindingValueType.Boolean), new("Provenance", BindingValueType.Boolean),
                new("Parameter", BindingValueType.Boolean), new("CanInherit", BindingValueType.Boolean),
                new("Effective", BindingValueType.Boolean), new("Indicator", BindingValueType.Boolean),
                new("Pair", BindingValueType.Boolean), new("ObjectLine", BindingValueType.Boolean),
                new("Continuation", BindingValueType.Boolean), new("ShowState", BindingValueType.Boolean),
                new("Focused", BindingValueType.Boolean), new("Review", BindingValueType.Boolean),
                new("Danger", BindingValueType.Boolean), new("MorePacks", BindingValueType.Boolean),
                new("Definition", BindingValueType.Boolean), new("HasVariants", BindingValueType.Boolean),
                new("Nested", BindingValueType.Boolean), new("Linked", BindingValueType.Boolean),
                new("SmallFold", BindingValueType.Boolean), new("Editing", BindingValueType.Boolean),
                new("Options", BindingValueType.Boolean),
                new("HasRate", BindingValueType.Boolean), new("ContinuationFold", BindingValueType.Boolean),
                new("HasInfoSwitch", BindingValueType.Boolean),
                new("ShowMatch", BindingValueType.Boolean),
                new("TreeRow", BindingValueType.Boolean), new("RecordRow", BindingValueType.Boolean),
                new("SwitchOn", BindingValueType.Boolean), new("SwitchOff", BindingValueType.Boolean),
                new("HasMode", BindingValueType.Boolean),
                new("RetryEdit", BindingValueType.Boolean),
                new("RecordInfo", BindingValueType.Boolean),
                new("Rate", BindingValueType.Number) { Slider = UiSliderScale.Continuous(.1f, 3f).WithoutReadout()
                    .WithCapturedDrag().WithPreviewText("primary", value => FrequencyLabel((double)(decimal)value)) },
                new("PlaybackMode", BindingValueType.Number) { Slider = UiSliderScale.Choices(
                    FieldText.Value(SettingsMode.Fallback), FieldText.Value(SettingsMode.Remix),
                    FieldText.Value(SettingsMode.Vanilla), FieldText.Value(SettingsMode.Disabled)) },
                new("Glyph", BindingValueType.Image), new("Connection", BindingValueType.Image)],
                [new("Choose", []), new("Other", []), new("Inspect", []), new("ToggleVariants", []),
                    new("PickLow", []), new("PickMiddle", []), new("PickHigh", []), new("SwitchInfo", []),
                    new("ApplyEdit", [])], [new("SetEdit")])
        };

    private static readonly BindingSlot<float> VolumeSlot = Schema.ResolveRead<float>("VolumeBar");
    private readonly BindingSlot<float> rateSlot, modeSlot;
    private readonly Dictionary<Caption, string> captions = new();
    private readonly Dictionary<Flag, bool> flags = new();
    private readonly Dictionary<Click, Action> actions = new();
    private readonly List<Item> items = new();
    private Dictionary<string, Row> rows = new(StringComparer.Ordinal);
    private BindingListSnapshot list;
    private long revision, commandRevision;
    private UiEventId? queryOperation, valueOperation;
    private bool stopped;
    internal string? Fault { get; private set; }
    internal void Stop() => stopped = true;

    public BindingSourceStamp CurrentStamp => new(RootId, revision);
    public BindingReadResult<string> Read(BindingSlot<string> slot) =>
        BindingReadResult<string>.Success(captions.GetValueOrDefault((Caption)slot.Index, ""));
    public BindingReadResult<bool> Read(BindingSlot<bool> slot) =>
        BindingReadResult<bool>.Success(flags.GetValueOrDefault((Flag)slot.Index));
    public BindingReadResult<UiImageSource> Read(BindingSlot<UiImageSource> slot)
    {
        if ((Picture)slot.Index == Picture.MixTarget)
            return BindingReadResult<UiImageSource>.Success(mixing is { } subject
                ? art.Thumbnail(subject) : art[RadioArt.Icon.Faders]);
        return BindingReadResult<UiImageSource>.Success(art[(Picture)slot.Index switch
        {
            Picture.Station => RadioArt.Icon.Station, Picture.Packs => RadioArt.Icon.Packs,
            Picture.Faders => RadioArt.Icon.Faders, Picture.Speaker => RadioArt.Icon.Speaker,
            Picture.Settings => RadioArt.Icon.Settings, Picture.Ruler => RadioArt.Icon.Ruler,
            _ => throw new ArgumentOutOfRangeException(nameof(slot))
        }]);
    }
    public BindingReadResult<float> Read(BindingSlot<float> slot) =>
        BindingReadResult<float>.Success(state.Output.Volume * 100f);

    public BindingProviderOutcome Request(in BindingSliderRequest request)
    {
        if (stopped || dialog != null || !state.Readable || Draft?.RequiresDecision == true ||
            request.ExpectedStamp != CurrentStamp || request.Port != VolumeSlot ||
            !flags[Flag.ShowRail] || !(request.Value is >= 0 and <= 100)) return BindingProviderOutcome.Rejected;
        return Slide(new SetVolume(FieldText.VolumeFactor(request.Value)));
    }

    private BindingProviderOutcome Slide(SettingsCommand command)
    {
        bool applied = false;
        Run(() => applied = Send(command));
        return applied ? BindingProviderOutcome.Requested : BindingProviderOutcome.Rejected;
    }
    public BindingReadResult<BindingListSnapshot> Read(BindingSlot<BindingListSnapshot> slot) =>
        slot.Index is 0 or 1 ? BindingReadResult<BindingListSnapshot>.Success(slot.Index == 0 ? list : mixerList)
            : BindingReadResult<BindingListSnapshot>.Failed("Unknown settings list");

    public BindingReadResult<IBindingSource> ReadRow(BindingSlot<BindingListSnapshot> slot,
        string itemKey, long expectedRevision)
    {
        if (!string.IsNullOrEmpty(itemKey))
        {
            if (slot.Index == 0 && expectedRevision == list.Revision && rows.TryGetValue(itemKey, out var row))
                return BindingReadResult<IBindingSource>.Success(row);
            if (slot.Index == 1 && expectedRevision == mixerList.Revision && mixer.TryGetValue(itemKey, out var dial))
                return BindingReadResult<IBindingSource>.Success(dial);
        }
        return BindingReadResult<IBindingSource>.Failed("Stale settings row");
    }

    public BindingReadResult<BindingTextReadback> ReadText(BindingSlot<string> slot)
    {
        var key = (Caption)slot.Index;
        if (key is not (Caption.Query or Caption.Value))
            return BindingReadResult<BindingTextReadback>.Failed("Not a text input");
        return BindingReadResult<BindingTextReadback>.Success(new(captions.GetValueOrDefault(key, ""),
            new(RootId, commandRevision), key == Caption.Query ? queryOperation : valueOperation));
    }

    public BindingProviderOutcome Request(in BindingTextWriteRequest request)
    {
        // A save-status repaint does not replace the draft or search field. Any actual
        // command (including an accepted keystroke) advances the lower bound.
        if (stopped || request.ExpectedRevision < commandRevision || request.ExpectedRevision > revision)
            return BindingProviderOutcome.Rejected;
        string value = request.Value;
        switch ((Write)request.Port.Index)
        {
            case Write.SetQuery when flags[Flag.Searchable]:
                queryOperation = request.OperationId;
                return Run(() => Search(value));
            case Write.SetValue when editing == "level":
                return WriteNumber(request);
            default: return BindingProviderOutcome.Rejected;
        }
    }

    public BindingProviderOutcome Request(in BindingInvocation invocation)
    {
        // A save receipt can repaint the footer between presentation and the click.
        // A different source, navigation, draft or content revision cannot reuse that click.
        if (stopped || invocation.ReadView?.Stamp is not { } seen || seen.Source != RootId ||
            seen.Revision < commandRevision || seen.Revision > revision ||
            !actions.TryGetValue((Click)invocation.Action.Index, out var action))
            return BindingProviderOutcome.Rejected;
        return Run(action, (Click)invocation.Action.Index is Click.Accept or Click.Cancel or Click.ResetWindow);
    }

    private BindingProviderOutcome WriteNumber(in BindingTextWriteRequest request)
    {
        if (!state.Readable || Draft == null || !OwnsField(request.Field) || request.OperationId == valueOperation)
            return BindingProviderOutcome.Rejected;
        var text = request.Value;
        var operation = request.OperationId;
        return Run(() =>
        {
            valueOperation = operation;
            numbers.Write(DraftText(text));
        }, keepEdit: true);
    }

    private BindingProviderOutcome Run(Action action, bool keepEdit = false)
    {
        if (stopped) return BindingProviderOutcome.Rejected;
        try
        {
            // Read the presented list before navigation, filtering or an edit
            // can replace its bindings, layout or root revision.
            ObserveList();
            if (keepEdit || ResolveEdit()) action();
            Rebuild();
            return BindingProviderOutcome.Requested;
        }
        catch (Exception error)
        {
            // A write may already have reached the owner. Freeze input immediately; never
            // retry or infer a save. The host frame (not this input callback) retires the page.
            stopped = true;
            Fault = "Binding:" + error.GetBaseException().GetType().Name;
            return BindingProviderOutcome.Rejected;
        }
    }

    private sealed record Channel(Assignments.Row Row, string State, bool Expanded, bool Focused, bool More, string Match);

    private sealed record Parameter(RadioArt.Icon Glyph, string Value);

    private sealed record Segments(string Low, string Middle, string High, Action First, Action Second, Action Third);

    private sealed record Item(string Key, string Label, string Detail = "", string Primary = "",
        Action? Choose = null, string Secondary = "", Action? Other = null, bool Selected = false,
        Channel? Patch = null, Parameter? Dial = null, bool Indicator = false, Impact Tone = Impact.Normal,
        string InfoContext = "", SettingsDefinition? Definition = null, Assignments.Disclosure? Fold = null,
        bool Nested = false, Segments? Options = null, float? Rate = null,
        string InfoSwitch = "", float Height = 82, bool? Switch = null, int? Mode = null,
        SettingsPawn? VoiceTarget = null, NamedVoice? NameTarget = null);

    private sealed class Row(SettingsModel model, Item item) : IBindingSource, ITextWriteSource, ISliderSource,
        IValueReader<UiImageSource>, IValueReader<float>
    {
        private readonly BindingSourceId id = new(RootId.Value + "/" + item.Key);
        private Item value = item;
        private bool narrow = model.Narrow;
        private string? edit = model.TextFor(item.Key);
        private bool retry = model.editing == item.Key && model.Draft?.RequiresDecision == true;
        private long stamp = 1;

        internal void Update(Item next)
        {
            string? text = model.TextFor(next.Key);
            bool review = text != null && model.Draft?.RequiresDecision == true;
            if (edit != text || retry != review || value.Switch != next.Switch || value.Mode != next.Mode ||
                value.Options != next.Options || value.Rate != next.Rate ||
                narrow != model.Narrow || value.Label != next.Label || value.Detail != next.Detail || value.Primary != next.Primary ||
                value.Secondary != next.Secondary || value.Selected != next.Selected ||
                value.Patch != next.Patch || value.Dial != next.Dial || value.Indicator != next.Indicator || value.Tone != next.Tone ||
                value.InfoContext != next.InfoContext || value.InfoSwitch != next.InfoSwitch ||
                value.Definition != next.Definition || value.Height != next.Height ||
                value.Fold != next.Fold || value.Nested != next.Nested ||
                value.VoiceTarget != next.VoiceTarget || !ReferenceEquals(value.NameTarget, next.NameTarget) ||
                (value.Choose == null) != (next.Choose == null) || (value.Other == null) != (next.Other == null))
                stamp++;
            narrow = model.Narrow;
            edit = text;
            retry = review;
            value = next;
        }

        public BindingSourceStamp CurrentStamp => new(id, stamp);
        public BindingReadResult<string> Read(BindingSlot<string> slot) =>
            BindingReadResult<string>.Success(slot.Index switch
            {
                0 => value.Label, 1 => value.Detail, 2 => value.Primary, 3 => value.Secondary,
                4 => T(value.Patch?.Expanded == true ? "US.Ice.Hide" : "US.Ice.Info"),
                5 => value.Dial?.Value ?? "", 6 => value.Patch?.State ?? "", 7 => value.InfoContext,
                8 => value.Fold is { } fold ? model.FoldLabel(fold) : "", 9 => edit ?? "",
                10 => value.Options?.Low ?? "", 11 => value.Options?.Middle ?? "", 12 => value.Options?.High ?? "",
                13 => value.InfoSwitch,
                14 => value.Patch?.Match ?? "",
                15 => T("US.Panel.Apply"),
                _ => ""
            });
        public BindingReadResult<bool> Read(BindingSlot<bool> slot) =>
            BindingReadResult<bool>.Success(slot.Index switch
            {
                0 => edit == null && value.Switch == null && value.Choose != null && !value.Selected && value.Tone == Impact.Normal,
                1 => value.Other != null && value.Dial == null,
                2 => value.Choose != null && value.Selected,
                3 => value.Patch is { Expanded: true, Focused: false },
                4 => value.Patch is { Expanded: true }, 5 => value.Dial != null && edit == null,
                6 => value.Dial != null && value.Other != null, 7 => value.Dial != null && value.Other == null,
                8 => value.Indicator,
                9 => value.Patch != null, 10 => value.Patch is { Row.Continuation: false },
                11 => value.Patch is { Row.Continuation: true }, 12 => value.Patch is { State.Length: > 0 },
                13 => value.Patch is { Focused: true },
                14 => value.Choose != null && value.Tone == Impact.Review,
                15 => value.Choose != null && value.Tone == Impact.Destructive,
                16 => value.Patch is { More: true },
                17 => value.Definition != null,
                18 => value.Fold.HasValue && !narrow, 19 => value.Nested,
                20 => value.Patch is { Row.Pack: not null } && (!narrow || !value.Patch.Row.Continuation),
                21 => value.Fold.HasValue && narrow, 22 => edit != null, 23 => value.Options != null,
                24 => value.Rate.HasValue,
                25 => value.Fold.HasValue && value.Patch is { Row.Continuation: true },
                26 => value.InfoSwitch.Length != 0,
                27 => value.Patch is { Match.Length: > 0 },
                28 => value.Patch != null || value.Definition != null,
                29 => value.Patch == null && value.Definition == null,
                30 => value.Switch == true, 31 => value.Switch == false, 32 => value.Mode.HasValue,
                33 => retry,
                34 => value.Patch == null && value.Definition == null && value.InfoContext.Length > 0,
                _ => false
            });

        public BindingReadResult<float> Read(BindingSlot<float> slot) =>
            BindingReadResult<float>.Success(slot == model.rateSlot ? value.Rate ?? 1f : value.Mode ?? 0);

        public BindingProviderOutcome Request(in BindingSliderRequest request)
        {
            if (model.stopped || model.dialog != null || !model.state.Readable || request.ExpectedStamp != CurrentStamp ||
                request.Node.ItemKey != value.Key || !ReferenceEquals(model.rows.GetValueOrDefault(value.Key), this))
                return BindingProviderOutcome.Rejected;
            if (value.Rate.HasValue && request.Port == model.rateSlot && request.Value is >= .1f and <= 3f)
                return model.Slide(new SetActivity((double)(decimal)request.Value));
            if (value.Mode.HasValue && request.Port == model.modeSlot && request.Value is 0f or 1f or 2f or 3f)
            {
                var mode = Modes[(int)request.Value];
                return model.Run(() => model.PickMode(mode));
            }
            return BindingProviderOutcome.Rejected;
        }

        public BindingReadResult<UiImageSource> Read(BindingSlot<UiImageSource> slot) =>
            BindingReadResult<UiImageSource>.Success(slot.Index switch
            {
                0 when value.Patch is { } pair => model.art.Thumbnail(pair.Row.Domain!.Target),
                0 when value.Definition is { } d => model.art.Thumbnail(d),
                0 => model.art[value.Dial?.Glyph ?? RadioArt.Icon.Packs],
                _ => model.art[value.Selected ? RadioArt.Icon.Linked : RadioArt.Icon.Open]
            });

        public BindingReadResult<BindingTextReadback> ReadText(BindingSlot<string> slot) =>
            BindingReadResult<BindingTextReadback>.Success(new(edit ?? "", CurrentStamp,
                edit == null ? null : model.valueOperation));

        public BindingProviderOutcome Request(in BindingTextWriteRequest request)
        {
            if (edit == null || model.stopped || model.dialog != null || request.ExpectedRevision != stamp ||
                request.Field.Node.Key != "rowValue" ||
                model.editing != value.Key || !ReferenceEquals(model.rows.GetValueOrDefault(value.Key), this))
                return BindingProviderOutcome.Rejected;
            return model.WriteNumber(request);
        }

        public BindingProviderOutcome Request(in BindingInvocation invocation)
        {
            if (model.stopped || invocation.ReadView?.Stamp != CurrentStamp || model.dialog != null ||
                !model.flags.GetValueOrDefault(Flag.ShowWork) ||
                !ReferenceEquals(model.rows.GetValueOrDefault(value.Key), this))
                return BindingProviderOutcome.Rejected;
            if (invocation.Action.Index == 2 && value.Patch != null)
                return model.Run(() => model.Inspect(value.Key));
            if (invocation.Action.Index == 3 && value.Fold is { } fold)
                return model.Run(() => model.assignments.Toggle(fold));
            if (invocation.Action.Index == 7 && value.InfoSwitch.Length != 0)
                return model.Run(() => model.identifiers = !model.identifiers);
            if (invocation.Action.Index == 8) return model.ApplyInline(value.Key, edit);
            var action = invocation.Action.Index switch
            {
                0 => value.Choose, 1 => value.Other, 4 => value.Options?.First,
                5 => value.Options?.Second, 6 => value.Options?.Third, _ => null
            };
            return action == null ? BindingProviderOutcome.Rejected : model.Run(action);
        }
    }

    // Each page remembers its ordinary view and its current search separately.
    // A new filter starts at its results, not at an old item that survived it.
    private readonly record struct Place(Screen Page, Assignments.Filter Filter, SettingsTarget? Subject = null,
        string? Detail = null, bool Profile = false);
    private readonly Dictionary<(Screen, bool), (Place Place, UiScrollAnchor? Anchor)> positions = new();
    private Place? showing;
    private UiScrollAnchor? visibleAnchor;

    private Place CurrentPlace()
    {
        var filter = new Assignments.Filter(Query);
        return screen switch
        {
            Screen.Voices => new(screen, assignments.Current),
            Screen.FallbackTargets or Screen.CreateTargets => new(screen,
                filter with { Assigned = TableFilter.Assigned }, Detail: TableFilter.SourceId),
            Screen.Actions or Screen.Sources or Screen.Presets => new(screen, filter, target, Profile: profile),
            Screen.Fields or Screen.FieldChoices => new(screen, filter, target,
                screen == Screen.Fields ? actionId : actionId + "/" + selectedField, profile),
            Screen.Fallback or Screen.Sounds => new(screen, filter,
                Detail: screen == Screen.Sounds ? table?.Key + "/" + fallbackAction : table?.Key),
            _ => new(screen, filter)
        };
    }

    // A frame can still see the previous snapshot during a transition. Only
    // take keys owned by the mounted list; a failed read isn't a scroll to zero.
    internal void ObserveList()
    {
        if (showing != null && Window != null && flags.GetValueOrDefault(Flag.HasRows)
            && Window.TryGetScrollAnchor("rows", out var anchor) && rows.ContainsKey(anchor.ItemKey))
            visibleAnchor = anchor;
    }

    private void LeaveList()
    {
        if (showing is not { } old) return;
        var slot = (old.Page, old.Filter.Searching);
        if (visibleAnchor.HasValue || !positions.TryGetValue(slot, out var saved) || saved.Place != old)
            positions[slot] = (old, visibleAnchor);
        visibleAnchor = null;
        showing = null;
    }

    private void PublishRows(IEnumerable<Item> visible)
    {
        var place = CurrentPlace();
        bool entering = showing != place;
        if (entering) LeaveList();
        showing = place;
        var next = new Dictionary<string, Row>(StringComparer.Ordinal);
        var heights = new List<float>();
        foreach (var item in visible)
        {
            if (rows.TryGetValue(item.Key, out var row)) row.Update(item);
            else row = new Row(this, item);
            next.Add(item.Key, row);
            heights.Add(item.Height + (item.Rate.HasValue || item.Mode.HasValue ? 42 : 0));
        }
        rows = next;
        UiScrollAnchor? restore = null;
        if (entering && next.Count > 0)
        {
            if (positions.TryGetValue((screen, place.Filter.Searching), out var saved) && saved.Place == place)
                restore = saved.Anchor is { } anchor && next.ContainsKey(anchor.ItemKey) ? anchor : null;
            else if (positions.Count > 0)
                restore = new UiScrollAnchor(next.Keys.First()); // new page or changed filters only
        }
        if (entering || list.Keys.IsDefault || !list.Keys.SequenceEqual(next.Keys) || !list.RowHeights.SequenceEqual(heights))
            list = new(list.Revision + 1, [.. next.Keys], [.. heights], anchor: restore);
    }
}
