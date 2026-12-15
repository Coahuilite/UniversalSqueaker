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

    // 0.2 has fixed-height list rows. Keep long keys out of the status and
    // buttons; the disclosure emits as many complete lines as the identity needs.
    private int ListWidth => contentWidth - 24 - (wide || mixing == null ? 204 : 0)
        - (mixing != null ? 358 : 0);
    private bool Narrow => ListWidth < 470;
    private string FoldLabel(Assignments.Disclosure fold) =>
        Narrow ? (fold.Open ? "− " : "+ ") + fold.Count : fold.Caption;

    // The binding source can be refreshed outside OnGUI. Size summaries in
    // logical units without asking Unity for an active GUI style.
    private static IEnumerable<string> Lines(string text, int width)
    {
        int start = 0, used = 0;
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
                yield return text[start..i];
                start = i;
                used = 0;
            }
            used += size;
        }
        yield return text[start..];
    }

    private static string Short(string text, int width)
    {
        if (Lines(text, width).First().Length == text.Length) return text;
        return Lines(text, Math.Max(20, width - 15)).First() + "…";
    }

    private IEnumerable<Item> WithInfo(IEnumerable<Item> visible)
    {
        foreach (var item in visible)
        {
            yield return item;
            if (item.Patch is not { Expanded: true } patch) continue;
            var row = patch.Row;
            var d = row.Domain!;
            var p = row.Pack;
            bool credits = p != null && (p.Source.Length > 0 || p.Author.Length > 0);
            bool ids = identifiers || !credits;
            var contents = ids
                ? new[] { row.Identity, p?.Key, d.Label, p?.Label, d.Status, row.Source, row.Definition?.PackageId }
                : new[] { T("US.Ice.Source") + "   " + p!.Source, T("US.Ice.Author") + "   " + p.Author };
            var details = contents.Append(CompareSelection(d)).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct()
                .SelectMany(s => Lines(s!, ListWidth - 80)).ToArray();
            int index = 0;
            if (credits)
            {
                yield return new Item("switch:" + item.Key, T(ids ? "US.Ice.Ids" : "US.Ice.Credits"), details[index++],
                    T(ids ? "US.Ice.Credits" : "US.Ice.Ids"), () => identifiers = !identifiers, Nested: item.Nested);
            }
            for (; index < details.Length; index += 2)
                yield return new Item("info:" + index + ":" + item.Key, details[index],
                    index + 1 < details.Length ? details[index + 1] : "", Nested: item.Nested);
        }
    }

    private void Filter(Assignments.Filter next)
    {
        assignments.Change(next);
    }

    private void Voices()
    {
        var f = assignments.Current;
        Heading(T("US.Ice.AssignTitle"), search: true);
        Tabs(f.ByPack ? 1 : 0,
            T("US.B.ByObject"), () => Filter(f with { ByPack = false }),
            T("US.Native.ByPack"), () => Filter(f with { ByPack = true }));
        Button(Click.Why, T("US.Native.Why"), () => Navigate(Screen.Diagnostics));
        Button(Click.Filters, T(filtersOpen ? "US.Panel.Less" : "US.Ice.Filters"), () => filtersOpen = !filtersOpen);
        // Collapsing the picker leaves every explicit condition visible and removable.
        flags[Flag.FiltersOpen] = filtersOpen || f.Assigned.HasValue || f.Missing;
        flags[Flag.ShowAssigned] = filtersOpen || f.Assigned == true;
        flags[Flag.ShowUnassigned] = filtersOpen || f.Assigned == false;
        flags[Flag.ShowMissing] = filtersOpen || f.Missing;
        flags[Flag.ShowConditions] = filtersOpen || f.Kind.HasValue || f.ShowPackless.HasValue;
        flags[Flag.ShowKind] = filtersOpen || f.Kind.HasValue;
        flags[Flag.HasKind] = f.Kind.HasValue;
        flags[Flag.CanShowPackless] = filtersOpen && f.CanShowPackless || f.ShowPackless.HasValue;
        string Condition(string label, bool active) => active ? label + "  ×" : label;
        Button(Click.Only, Condition(T("US.Panel.Assigned"), f.Assigned == true), () => Filter(f.ToggleStatus(true)));
        Button(Click.Unassigned, Condition(T("US.Native.Unassigned"), f.Assigned == false), () => Filter(f.ToggleStatus(false)));
        Button(Click.Missing, Condition(T("US.Panel.Missing"), f.Missing), () => Filter(f with { Missing = !f.Missing }));
        Button(Click.Kind, f.KindLabel, () => Filter(f.NextKind()));
        Button(Click.ClearKind, "×", () => Filter(f with { Kind = null }));
        Button(Click.Packless, Condition(Mark(f.IncludePackless && f.ShowPackless == null, f.PacklessLabel),
            f.ShowPackless.HasValue), () => Filter(f.TogglePackless()));

        assignments.Update(state);
        captions[Caption.Count] = assignments.Summary;
        captions[Caption.SearchNote] = T(f.Assigned.HasValue ? "US.Panel.Retained"
            : !f.ByPack && (f.Searching || f.Missing) ? "US.Panel.CountHits" : "US.Native.SearchHint");
        var output = state.Output;
        if (output.Mode is SettingsMode.Disabled or SettingsMode.Vanilla || output.Volume == 0f)
        {
            flags[Flag.HasNotice] = true;
            captions[Caption.Notice] = output.Mode is SettingsMode.Disabled or SettingsMode.Vanilla
                ? T("US.Panel.Route." + output.Mode) : T("US.Ice.Muted");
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

    private Item LibraryItem(Assignments.Row row)
    {
        int width = ListWidth - (row.Nested ? 64 : 46);
        int foldWidth = row.Fold.HasValue ? Narrow ? 54 : 114 : 0;
        if (row.Domain is not { } d)
        {
            var definition = row.Definition!;
            string identity = (definition.IsXenotype ? "xenotype:" : "race:") + definition.DefName;
            string source = row.MatchNote.Length > 0 ? row.MatchNote : row.Source;
            return new(identity, Short(row.Label, width - 52 - foldWidth), Short(row.Identity, width - 52 - foldWidth),
                T("US.Native.NoPack"), InfoContext: Short(source, width - 108), Definition: definition,
                Fold: row.Fold, Nested: row.Nested);
        }

        var p = row.Pack;
        var target = d.Target;
        bool byPack = assignments.Current.ByPack && p != null;
        bool focused = !row.Continuation && mixing == target;
        bool tune = !row.Continuation && !row.Recovery && d.Editable;
        string key = "pack:" + Address(target) + ":" + p?.Key;
        string status = row.Recovery || p == null ? "" : p.Missing ? T("US.Panel.Missing")
            : !p.Available ? T("US.Panel.RetainedKey") : !p.HasBoundSounds ? T("US.Panel.EmptyPack") : row.Status;
        if (row.Alternative && p is { Available: true, HasBoundSounds: true }) status = T("US.Panel.Alternative");
        var channel = new Channel(row, status, expanded == key, focused);
        string title = row.Label;
        string name = row.Recovery ? T("US.Panel.Removed") : row.PackLabel;
        if (row.MatchNote.Length > 0)
        {
            if (row.Continuation) name += "  ·  " + row.MatchNote;
            else title += "  ·  " + row.MatchNote;
        }
        else if (!Narrow) title += "  ·  " + row.Kind;
        string primary = "";
        Action? choose = null;
        if (row.Recovery)
        {
            primary = T("US.Panel.Replacements");
            choose = () => Filter(assignments.Current with { ByPack = false });
        }
        else if (state.Readable && p is { Missing: true })
        {
            primary = T("US.Panel.Remove") + "…";
            choose = () => dialog = new(T("US.Panel.RemoveTitle"),
                row.Confirmation[..^p.Key.Length] + string.Join("\n", Lines(p.Key, contentWidth * 4 / 5 - 80)),
                T("US.Panel.Remove"), () => Send(new RemoveMissingPack(target, p.Key)), Tone: Impact.Destructive);
        }
        else if (state.Readable && d.Editable && p is { Available: true })
        {
            primary = T(p.Selected ? "US.Native.Unassign" : "US.Panel.Assign");
            choose = () => Send(new SetPack(target, p.Key, !p.Selected));
        }

        int lead = width - 82 - foldWidth - (tune ? 76 : 0);
        int second = width - (Narrow && row.Continuation ? 0 : 38) - (status == "" ? 0 : 100) - (choose == null ? 0 : 102)
            - (row.Continuation ? 68 : 0);
        bool more = row.Continuation && p!.Available;
        string first = more ? Short(name, width - (row.Fold.HasValue ? 138 : 22)) : Short(byPack ? name : title, lead);
        string detail = more ? "" : Short(byPack ? title : name, second);
        return new(key, first, detail,
            primary, choose, T(focused ? "US.Ice.Mixing" : mixing == null ? "US.B.Tuning" : "US.Ice.SwitchMix"),
            tune && !focused ? () => Tune(d) : null, p is { Selected: true, Available: true }, channel,
            Tone: p?.Missing == true ? Impact.Destructive : Impact.Normal, Fold: row.Fold, Nested: row.Nested);
    }
}
