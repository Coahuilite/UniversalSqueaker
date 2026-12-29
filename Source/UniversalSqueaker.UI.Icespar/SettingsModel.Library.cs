using System.Globalization;
using Verse;

namespace UniversalSqueaker.UI.Icespar;

internal sealed partial class SettingsModel
{
    private bool filtersOpen;
    private string? expanded;
    private bool identifiers;

    private void Inspect(string key)
    {
        expanded = expanded == key ? null : key;
        identifiers = false;
    }

    private int ListWidth => contentWidth - 24 - (flags.GetValueOrDefault(Flag.ShowRail) ? 204 : 0)
        - (flags.GetValueOrDefault(Flag.ShowMixer) ? 358 : 0);
    private bool Narrow => ListWidth < 470;
    private string FoldLabel(Assignments.Disclosure fold) =>
        Narrow ? (fold.Open ? "− " : "+ ") + fold.Count : fold.Caption;

    // The binding source can be refreshed outside OnGUI. Size summaries in
    // logical units without asking Unity for an active GUI style.
    private static IEnumerable<string> Lines(string text, int width)
    {
        int start = 0, used = 0, afterSpace = 0, usedAtSpace = 0;
        var chars = StringInfo.GetTextElementEnumerator(text);
        while (chars.MoveNext())
        {
            int i = chars.ElementIndex;
            int size = text[i] switch
            {
                'i' or 'l' or 't' or ' ' or '.' or ':' or '/' => 5,
                'M' or 'W' or 'm' or 'w' => 14,
                >= 'A' and <= 'Z' => 11,
                < '\u0080' => 9,
                _ => 17
            };
            if (i > start && used + size > width)
            {
                // Prefer word boundaries in prose, but still wrap unbroken identifiers.
                int end = afterSpace > start ? afterSpace : i;
                yield return text[start..end].TrimEnd();
                used = end == i ? 0 : used - usedAtSpace;
                start = end;
            }
            used += size;
            if (text[i] == ' ')
            {
                afterSpace = i + 1;
                usedAtSpace = used;
            }
        }
        yield return text[start..];
    }

    // Keep the identity and the disclosure in the same anchored row. Short
    // continuation rows don't reserve another full line for a missing sibling.
    private Item WithInfo(Item item)
    {
        if (item.Patch is not { Expanded: true } patch) return item;
        var row = patch.Row;
        var d = row.Domain!;
        var p = row.Pack;
        bool credits = p != null && (p.Source.Length > 0 || p.Author.Length > 0);
        bool ids = identifiers || !credits;
        var contents = ids
            ? new[] { row.Identity, p?.Key, d.Label, p?.Label, d.Status, row.Source, row.Definition?.PackageId }
            : new[] { T("US.Ice.Source") + "   " + p!.Source, T("US.Ice.Author") + "   " + p.Author };
        var details = contents.Append(CompareSelection(d)).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct()
            .SelectMany(s => Lines(s!, ListWidth - 110)).ToArray();
        return item with
        {
            InfoContext = string.Join("\n", details),
            InfoSwitch = credits ? T(ids ? "US.Ice.Credits" : "US.Ice.Ids") : "",
            Height = item.Height + 16 + 22 * details.Length + (credits ? 30 : 0)
        };
    }

    private void Filter(Assignments.Filter next)
    {
        assignments.Change(next);
    }

    private void Voices()
    {
        var f = assignments.Current;
        assignments.Update(state);
        Heading(T("US.Ice.AssignTitle"), search: true);
        Tabs(f.ByPack ? 1 : 0,
            T("US.B.ByObject"), () => Filter(f with { ByPack = false }),
            T("US.Native.ByPack"), () => Filter(f with { ByPack = true }));
        Button(Click.Why, T("US.Native.Why"), () => Navigate(Screen.Diagnostics));
        Button(Click.Filters, T(filtersOpen ? "US.Panel.Less" : "US.Ice.Filters"), () => filtersOpen = !filtersOpen);
        // Collapsing the picker leaves every explicit condition visible and removable.
        flags[Flag.FiltersOpen] = filtersOpen || f.Assigned.HasValue;
        flags[Flag.ShowAssigned] = filtersOpen || f.Assigned == true;
        flags[Flag.ShowUnassigned] = filtersOpen || f.Assigned == false;
        flags[Flag.ShowIssues] = filtersOpen || f.Missing || f.Unloaded
            || assignments.UnloadedCount > 0 || assignments.MissingCount > 0;
        flags[Flag.ShowConditions] = filtersOpen || f.Kind.HasValue || f.ShowPackless.HasValue;
        flags[Flag.ShowKind] = filtersOpen || f.Kind.HasValue;
        flags[Flag.HasKind] = f.Kind.HasValue;
        flags[Flag.CanShowPackless] = filtersOpen && f.CanShowPackless || f.ShowPackless.HasValue;
        string Condition(string label, bool active) => active ? label + "  ×" : label;
        Button(Click.Only, Condition(T("US.Panel.Assigned"), f.Assigned == true), () => Filter(f.ToggleStatus(true)));
        Button(Click.Unassigned, Condition(T("US.Native.Unassigned"), f.Assigned == false), () => Filter(f.ToggleStatus(false)));
        Button(Click.Missing, Condition(assignments.MissingLabel, f.Missing),
            () => Filter(f.ToggleIssue(Assignments.Issue.MissingPack)));
        Button(Click.Unloaded, Condition(assignments.UnloadedLabel, f.Unloaded),
            () => Filter(f.ToggleIssue(Assignments.Issue.UnloadedTarget)));
        Button(Click.Kind, f.KindLabel, () => Filter(f.NextKind()));
        Button(Click.ClearKind, "×", () => Filter(f with { Kind = null }));
        Button(Click.Packless, Condition(Mark(f.IncludePackless && f.ShowPackless == null, f.PacklessLabel),
            f.ShowPackless.HasValue), () => Filter(f.TogglePackless()));

        captions[Caption.Count] = assignments.Summary;
        captions[Caption.SearchNote] = T(f.Assigned.HasValue ? "US.Panel.Retained"
            : !f.ByPack && (f.Searching || f.Missing || f.Unloaded) ? "US.Panel.CountHits" : "US.Native.SearchHint");
        var output = state.Output;
        if (!output.Enabled || output.Status.Muted)
        {
            flags[Flag.HasNotice] = true;
            captions[Caption.Notice] = !output.Enabled
                ? T("US.Panel.Route.Disabled") : T("US.Ice.Muted");
            if (!output.Enabled && state.Readable)
            {
                flags[Flag.CanEnable] = true;
                Button(Click.Enable, T("US.Panel.UsePacks"), () => Send(new SetSwitch(SettingsSwitch.Enabled, true)));
            }
        }
        if (assignments.Rows.Count > 0) return;

        bool filtered = f.Narrowed || f.Searching;
        flags[Flag.Empty] = true;
        captions[Caption.EmptyTitle] = T(filtered ? "US.Panel.NoMatches" : "US.Native.NoPack");
        captions[Caption.Hint] = filtered ? "" : T("US.Native.NoPacks");
        flags[Flag.CanReset] = filtered || f.ByPack;
        if (flags[Flag.CanReset])
            Button(Click.Reset, T("US.Panel.ClearFilters"), () =>
            {
                queryOperation = null;
                searches.Remove(Screen.Voices);
                Filter(new Assignments.Filter(""));
            });
    }

    private IEnumerable<Item> LibraryRows() => assignments.Rows.Select(LibraryItem);

    private Item LibraryItem(Assignments.Row row)
    {
        // Allow for the strip padding, gutter, scrollbar and actual branch lines.
        int width = ListWidth - 24 - (row.Nested ? 18 : 0) - (row.Continuation ? 18 : 0);
        string query = row.MatchNote.Length > 0 ? assignments.Current.Query.Trim() : "";
        bool Shows(string text) => query.Length == 0 || text.Contains(query, StringComparison.OrdinalIgnoreCase);
        string Clip(string text, int room, bool heading = false) =>
            FieldText.Excerpt(text, heading ? room * 4 / 5 : room, query);
        int foldWidth = row.Fold.HasValue ? Narrow ? 54 : 114 : 0;
        if (row.Domain is not { } d)
        {
            var definition = row.Definition!;
            string identity = (definition.IsXenotype ? "xenotype:" : "race:") + definition.DefName;
            int room = width - 52 - foldWidth;
            string label = Clip(row.Label, room, heading: true);
            string id = Clip(row.Identity, room);
            string source = Shows(label) || Shows(id) ? row.Source : row.MatchNote;
            return new(identity, label, id,
                T("US.Native.NoPack"), InfoContext: Clip(source, width - 108), Definition: definition, Height: 78,
                Fold: row.Fold, Nested: row.Nested);
        }

        var p = row.Pack;
        var target = d.Target;
        bool byPack = assignments.Current.ByPack && p != null;
        bool focused = !row.Continuation && mixing == target;
        bool tune = !row.Continuation && !row.Recovery && d.Editable;
        string key = "pack:" + Address(target) + ":" + p?.Key;
        string status = row.Recovery || p == null ? ""
            : p.Available && !p.HasBoundSounds ? T("US.Panel.EmptyPack") : row.Status;
        if (row.Alternative && p is { Available: true, Selected: false, HasBoundSounds: true })
            status = T("US.Panel.Alternative");
        string title = row.Label;
        string name = row.Recovery ? T("US.Panel.Removed") : row.PackLabel;
        string primary = "";
        Action? choose = null;
        if (row.Recovery)
        {
            primary = T("US.Panel.Replacements");
            choose = () => Filter(assignments.Current with { ByPack = false });
        }
        else if (state.Readable && row.CanRemove)
        {
            primary = T("US.Panel.Remove") + "…";
            choose = () => dialog = new(T("US.Panel.RemoveTitle"),
                string.Join("\n", row.Confirmation.Split('\n').SelectMany(line => Lines(line, contentWidth * 4 / 5 - 80))),
                T("US.Panel.Remove"), () => Send(row.Removal), Tone: Impact.Destructive);
        }
        else if (state.Readable && d.Editable && p is { Available: true })
        {
            primary = T(p.Selected ? "US.Native.Unassign" : "US.Panel.Assign");
            choose = () => Send(new SetPack(target, p.Key, !p.Selected));
        }

        int lead = width - 82 - foldWidth - (tune || focused ? 76 : 0);
        bool linked = p != null && (!Narrow || !row.Continuation);
        int second = width - (linked ? 38 : 0) - (status == "" ? 0 : 100) - (choose == null ? 0 : 102)
            - (row.Continuation ? 52 : 0);
        string qualified = title + "  ·  " + row.Kind;
        if (!Narrow && Clip(qualified, byPack ? second : lead, heading: !byPack) == qualified) title = qualified;
        // A missing key is a summary, not a pack title. Only give it a separate
        // line when the mixer leaves too little space for a useful excerpt.
        string summary = Clip(byPack ? title : name, second);
        bool more = row.Continuation && name != summary && (!row.CanRemove || second < 88);
        bool compact = row.Continuation && !more;
        string first = more ? Clip(name, width)
            : row.Continuation ? "" : Clip(byPack ? name : title, lead, heading: true);
        string detail = more ? "" : summary;
        string note = "";
        if (!Shows(first) && !Shows(detail))
        {
            string reason = row.MatchNote;
            if (row.PackMatch && reason == p?.Author) reason = T("US.Ice.Author") + " · " + reason;
            else if (reason == p?.Source || reason == row.Definition?.Source || reason == row.Baseline?.Source)
                reason = T("US.Ice.Source") + " · " + reason;
            note = Clip(reason, width);
        }
        var channel = new Channel(row, status, expanded == key, focused, more, note);
        return WithInfo(new(key, first, detail,
            primary, choose, T(focused ? "US.Ice.Mixing" : mixing == null ? "US.B.Tuning" : "US.Ice.SwitchMix"),
            tune && !focused ? () => Tune(d) : null, p is { Selected: true, Available: true }, channel,
            Tone: row.CanRemove ? Impact.Destructive : Impact.Normal, Fold: row.Fold, Nested: row.Nested,
            Height: (compact ? 46 : 78) + (note.Length > 0 ? 24 : 0)
                + (row.Continuation && row.Fold.HasValue ? 34 : 0)));
    }
}
