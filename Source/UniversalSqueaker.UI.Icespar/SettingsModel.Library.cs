using Verse;

namespace UniversalSqueaker.UI.Icespar;

internal sealed partial class SettingsModel
{
    private bool filtersOpen;

    private void Voices()
    {
        var f = assignments.Current;
        bool narrowed = f.Kind != null || f.SelectedOnly;
        bool searched = !string.IsNullOrWhiteSpace(f.Query);
        void Filter(Assignments.Filter next)
        {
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
                () => Filter(f with { SelectedOnly = !f.SelectedOnly }));
        }

        assignments.Update(state.Domains);
        var rows = assignments.Rows;
        var duplicates = rows.GroupBy(r => (r.Domain.Label, r.Pack?.Label))
            .Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        int assigned = 0, pairs = 0;
        foreach (var (domain, pack) in rows)
        {
            // A shipped table may refer to a mod the player has never installed.
            // Keep it searchable. Never suppress a stored pack, even if unavailable.
            if (pack == null && !domain.Editable && state.Readable && !searched) continue;
            if (pack != null) pairs++;
            if (pack?.Selected == true) assigned++;
            ChannelRow(domain, pack, f.ByPack, duplicates.Contains((domain.Label, pack?.Label)));
        }

        var count = "US.Native.AssignedCount".Translate(assigned, pairs).ToString();
        captions[Caption.Count] = count + "    ·    " + T(f.SelectedOnly ? "US.Panel.Retained" : "US.Native.SearchHint");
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

    private void ChannelRow(SettingsDomain d, SettingsPack? p, bool byPack, bool duplicate)
    {
        var target = d.Target;
        bool assigned = p?.Selected == true;
        bool editable = p is { Available: true } && state.Readable && d.Editable;
        string kind = Kind(target.Kind);
        string pack = p?.Label ?? T("US.Native.NoPack");
        string status = p == null ? d.Status : T(assigned ? "US.Panel.Assigned" : "US.Native.Unassigned") +
            "  ·  " + T(!p.Available ? "US.Basic.Missing" : p.HasBoundSounds ? "US.Native.HasSounds" : "US.Panel.NoBoundEntries");
        string name = d.Label;
        if (duplicate)
        {
            name += "  ·  " + Id(target);
            if (p != null) pack += "  ·  " + p.Key;
        }

        string info = Name(d) + "\n" + d.Status;
        if (p != null)
        {
            info += "\n\n" + p.Label + "\n" + status + "\n" + p.Key;
            if (p.Author != "") info += "\n" + T("US.Ice.Author") + "    " + p.Author;
            if (p.Source != "") info += "\n" + T("US.Ice.Source") + "    " + p.Source;
        }
        var glyph = target.Kind switch
        {
            SettingsKind.Pawn => RadioArt.Icon.Pawn,
            SettingsKind.WorldObject => RadioArt.Icon.World,
            _ => RadioArt.Icon.Thing
        };
        var channel = new Channel(byPack ? RadioArt.Icon.Packs : glyph, byPack ? name : pack,
            byPack ? kind : status, T("US.Panel.Details"), info);
        items.Add(new("pack:" + Address(target) + ":" + p?.Key, byPack ? pack : name, byPack ? status : kind,
            T(assigned ? "US.Native.Unassign" : "US.Panel.Assign"),
            editable ? () => Send(new SetPack(target, p!.Key, !assigned)) : null,
            T("US.B.Tuning"), () => SelectTarget(target), assigned, channel));
    }
}
