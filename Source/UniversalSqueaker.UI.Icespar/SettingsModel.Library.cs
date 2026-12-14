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

    // Insert after paging: opening the last item never moves it to another page.
    // The extra line is read from the same pair and has no assignment action.
    private IEnumerable<Item> WithInfo(IEnumerable<Item> visible)
    {
        foreach (var item in visible)
        {
            yield return item;
            if (item.Patch is not { Expanded: true } patch) continue;
            var d = patch.Domain;
            var p = patch.Pack;
            bool credits = p != null && (p.Source.Length > 0 || p.Author.Length > 0);
            bool ids = identifiers || !credits;
            string label = ids ? Kind(d.Target.Kind) + "  ·  " + Id(d.Target)
                : T("US.Ice.Source") + "    " + (p!.Source == "" ? "—" : p.Source);
            string note = ids ? p?.Key ?? d.Status : T("US.Ice.Author") + "    " + (p!.Author == "" ? "—" : p.Author);
            string context = ids && p != null && mixing == null ? d.Status : CompareSelection(d);
            yield return new Item("info:" + item.Key, label, note, T(ids ? "US.Ice.Credits" : "US.Ice.Ids"),
                credits ? () => identifiers = !identifiers : null, InfoContext: context);
        }
    }

    private void Voices()
    {
        var f = assignments.Current;
        bool narrowed = f.Kind != null || f.SelectedOnly || f.CanShowPackless && f.ShowPackless.HasValue;
        bool searched = !string.IsNullOrWhiteSpace(f.Query);
        void Filter(Assignments.Filter next)
        {
            expanded = null;
            assignments.Change(next);
            Page = 0;
        }

        Heading(T("US.Ice.AssignTitle"), search: true);
        Tabs(f.ByPack ? 1 : 0,
            T("US.B.ByObject"), () => Filter(f with { ByPack = false }),
            T("US.Native.ByPack"), () => Filter(f with { ByPack = true }));
        Button(Click.Why, T("US.Native.Why"), () => Navigate(Screen.Diagnostics));
        Button(Click.Filters, Mark(narrowed, T(filtersOpen ? "US.Panel.Less" : "US.Ice.Filters")),
            () => filtersOpen = !filtersOpen);
        flags[Flag.FiltersOpen] = filtersOpen;
        if (filtersOpen)
        {
            Button(Click.Kind, f.Kind is { } kind ? Kind(kind) : T("US.Panel.AllKinds"),
                () => Filter(f with { Kind = f.Kind switch
                {
                    null => SettingsKind.Pawn, SettingsKind.Pawn => SettingsKind.Thing,
                    SettingsKind.Thing => SettingsKind.WorldObject, _ => null
                }}));
            Button(Click.Only, Mark(f.SelectedOnly, T("US.Panel.SelectedOnly")),
                () => Filter(f.OnlyAssigned(!f.SelectedOnly)));
            flags[Flag.CanShowPackless] = f.CanShowPackless;
            if (f.CanShowPackless)
                Button(Click.Packless, Mark(f.IncludePackless, T("US.Panel.ShowPackless")),
                    () => Filter(f.WithPackless(!f.IncludePackless)));
        }

        assignments.Update(state);
        var rows = assignments.Rows;
        var duplicates = rows.GroupBy(r => (r.Domain.Label, r.Pack?.Label))
            .Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        int assigned = 0, pairs = 0;
        foreach (var (domain, pack, definition) in rows)
        {
            if (pack != null) pairs++;
            if (pack?.Selected == true) assigned++;
            ChannelRow(domain, pack, definition, f.ByPack, duplicates.Contains((domain.Label, pack?.Label)));
        }
        foreach (var d in assignments.Packless)
        {
            string key = (d.IsXenotype ? "xenotype:" : "race:") + d.DefName;
            items.Add(new(key, d.Label, FieldText.DefinitionKind(d) + "  ·  " + d.DefName,
                T("US.Native.NoPack"), InfoContext: FieldText.DefinitionSource(d), Definition: true));
        }

        captions[Caption.Count] = pairs == 0 && items.Count != 0
            ? "US.Panel.PacklessCount".Translate(items.Count)
            : "US.Native.AssignedCount".Translate(assigned, pairs);
        captions[Caption.SearchNote] = T(f.SelectedOnly ? "US.Panel.Retained" : "US.Native.SearchHint");
        var output = state.Output;
        if (output.Mode is SettingsMode.Disabled or SettingsMode.Vanilla || output.Volume == 0f)
        {
            flags[Flag.HasNotice] = true;
            captions[Caption.Notice] = output.Mode is SettingsMode.Disabled or SettingsMode.Vanilla
                ? T("US.Panel.Route." + output.Mode) : T("US.Ice.Muted");
        }
        if (items.Count > 0) return;

        bool filtered = narrowed || searched;
        flags[Flag.Empty] = true;
        captions[Caption.EmptyTitle] = T(!filtered ? "US.Native.NoPack"
            : f.SelectedOnly ? "US.Panel.NoAssignments" : "US.Panel.NoMatches");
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

    private void ChannelRow(SettingsDomain d, SettingsPack? p, SettingsDefinition? definition, bool byPack, bool duplicate)
    {
        var target = d.Target;
        bool assigned = p?.Selected == true;
        bool editable = p is { Available: true } && state.Readable && d.Editable;
        string kind = definition == null ? Kind(target.Kind) : FieldText.DefinitionKind(definition);
        string pack = p?.Label ?? T("US.Native.NoPack");
        string status = p == null ? d.Editable ? T("US.B.NoPackHelp") : d.Status
            : T(assigned ? "US.Panel.Assigned" : "US.Native.Unassigned") +
            " · " + T(!p.Available ? "US.Basic.Missing" : p.HasBoundSounds ? "US.Native.HasSounds" : "US.Panel.NoBoundEntries");
        string name = d.Label;
        if (duplicate)
        {
            name += "  ·  " + Id(target);
            if (p != null) pack += "  ·  " + p.Key;
        }

        string key = "pack:" + Address(target) + ":" + p?.Key;
        var channel = new Channel(byPack, byPack ? name : pack, byPack ? kind : status, status, d, p, expanded == key);
        items.Add(new(key, byPack ? pack : name, byPack ? status : kind,
            T(assigned ? "US.Native.Unassign" : "US.Panel.Assign"),
            editable ? () => Send(new SetPack(target, p!.Key, !assigned)) : null,
            T("US.B.Tuning"), p != null || d.Editable ? () => Tune(d) : null, assigned, channel));
    }
}
