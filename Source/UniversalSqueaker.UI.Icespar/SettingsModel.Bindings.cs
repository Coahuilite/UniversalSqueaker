using ProjectCalcite.Core.Contracts;

namespace UniversalSqueaker.UI.Icespar;

// Binding slots are independently numbered by type, in the order of Calcite.Validation.json.
// Row keys, row source objects and list membership have separate lifetimes.
internal sealed partial class SettingsModel : IListBindingSource, ITextWriteSource
{
    private enum Caption
    {
        Voices, Tuning, System, Mode, First, Second, Third, Fourth, Back, Heading,
        Previous, Position, Next, Search, Query, Clear, Prompt, Description, Value, Cancel, Accept, Status, Retry, Close
    }
    private enum Flag { Browsing, HasFourth, HasBack, HasPrevious, Paged, HasNext, Searchable, Editing, HasInput, CanAccept, CanRetry }
    private enum Click { Voices, Tuning, System, Mode, First, Second, Third, Fourth, Back, Previous, Next, Clear, Cancel, Accept, Retry, Close }
    private enum Write { SetQuery, SetValue }
    private static readonly BindingSourceId RootId = new("coahuilite.universalsqueaker:settings");

    internal static readonly BindingSchema Schema = new(
        [.. Enum.GetNames<Caption>().Select(k => new BindingReadDeclaration(k, BindingValueType.String)),
         .. Enum.GetNames<Flag>().Select(k => new BindingReadDeclaration(k, BindingValueType.Boolean)),
         new("Rows", BindingValueType.List)],
        Enum.GetNames<Click>().Select(k => new BindingActionDeclaration("Go" + k, [])),
        Enum.GetNames<Write>().Select(k => new BindingTextWriteDeclaration(k)));

    internal static readonly IReadOnlyDictionary<string, BindingSchema> RowSchemas =
        new Dictionary<string, BindingSchema>
        {
            ["Rows"] = new([
                new("Label", BindingValueType.String), new("Detail", BindingValueType.String),
                new("Primary", BindingValueType.String), new("Secondary", BindingValueType.String),
                new("HasPrimary", BindingValueType.Boolean), new("HasSecondary", BindingValueType.Boolean),
                new("Selected", BindingValueType.Boolean)], [new("Choose", []), new("Other", [])])
        };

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
    public BindingReadResult<BindingListSnapshot> Read(BindingSlot<BindingListSnapshot> slot) =>
        slot.Index == 0 ? BindingReadResult<BindingListSnapshot>.Success(list)
            : BindingReadResult<BindingListSnapshot>.Failed("Unknown settings list");

    public BindingReadResult<IBindingSource> ReadRow(BindingSlot<BindingListSnapshot> slot,
        string itemKey, long expectedRevision) =>
        slot.Index == 0 && expectedRevision == list.Revision && !string.IsNullOrEmpty(itemKey)
            && rows.TryGetValue(itemKey, out var row)
            ? BindingReadResult<IBindingSource>.Success(row)
            : BindingReadResult<IBindingSource>.Failed("Stale settings row");

    public BindingReadResult<BindingTextReadback> ReadText(BindingSlot<string> slot)
    {
        var key = (Caption)slot.Index;
        if (key is not (Caption.Query or Caption.Value))
            return BindingReadResult<BindingTextReadback>.Failed("Not a text input");
        return BindingReadResult<BindingTextReadback>.Success(new(captions.GetValueOrDefault(key, ""),
            CurrentStamp, key == Caption.Query ? queryOperation : valueOperation));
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
            case Write.SetValue when flags[Flag.HasInput]:
                valueOperation = request.OperationId;
                return Run(() => draft = value);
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
        return Run(action);
    }

    private BindingProviderOutcome Run(Action action)
    {
        if (stopped) return BindingProviderOutcome.Rejected;
        try
        {
            action();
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

    private sealed record Item(string Key, string Label, string Detail = "", string Primary = "",
        Action? Choose = null, string Secondary = "", Action? Other = null, bool Selected = false);

    private sealed class Row(SettingsModel model, Item item) : IBindingSource
    {
        private readonly BindingSourceId id = new(RootId.Value + "/" + item.Key);
        private Item value = item;
        private long stamp = 1;

        internal void Update(Item next)
        {
            if (value.Label != next.Label || value.Detail != next.Detail || value.Primary != next.Primary ||
                value.Secondary != next.Secondary || value.Selected != next.Selected ||
                (value.Choose == null) != (next.Choose == null) || (value.Other == null) != (next.Other == null))
                stamp++;
            value = next;
        }

        public BindingSourceStamp CurrentStamp => new(id, stamp);
        public BindingReadResult<string> Read(BindingSlot<string> slot) =>
            BindingReadResult<string>.Success(slot.Index switch
            {
                0 => value.Label, 1 => value.Detail, 2 => value.Primary, 3 => value.Secondary, _ => ""
            });
        public BindingReadResult<bool> Read(BindingSlot<bool> slot) =>
            BindingReadResult<bool>.Success(slot.Index switch
            {
                0 => value.Choose != null && !value.Selected, 1 => value.Other != null,
                2 => value.Choose != null && value.Selected, _ => false
            });

        public BindingProviderOutcome Request(in BindingInvocation invocation)
        {
            if (model.stopped || invocation.ReadView?.Stamp != CurrentStamp || model.dialog != null ||
                !ReferenceEquals(model.rows.GetValueOrDefault(value.Key), this))
                return BindingProviderOutcome.Rejected;
            var action = invocation.Action.Index switch { 0 => value.Choose, 1 => value.Other, _ => null };
            return action == null ? BindingProviderOutcome.Rejected : model.Run(action);
        }
    }

    private void PublishRows(IEnumerable<Item> visible)
    {
        var next = new Dictionary<string, Row>(StringComparer.Ordinal);
        foreach (var item in visible)
        {
            if (rows.TryGetValue(item.Key, out var row)) row.Update(item);
            else row = new Row(this, item);
            next.Add(item.Key, row);
        }
        rows = next;
        if (list.Keys.IsDefault || !list.Keys.SequenceEqual(next.Keys))
            list = new(list.Revision + 1, [.. next.Keys]);
    }
}
