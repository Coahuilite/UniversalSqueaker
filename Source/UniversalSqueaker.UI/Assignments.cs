using System;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace UniversalSqueaker.UI;

// An assignment's address is the target plus the pack key. Browsing definitions
// cannot create a domain, write a selection or choose an editing target.
internal sealed class Assignments
{
    internal readonly record struct Filter(string Query = "", SettingsKind? Kind = null,
        bool SelectedOnly = false, bool ByPack = false, bool? ShowPackless = null)
    {
        // A search reveals matches by default. A player can narrow that search to
        // packs, or explicitly keep the whole directory open when clearing it.
        internal bool CanShowPackless => !ByPack && Kind is null or SettingsKind.Pawn;
        internal bool IncludePackless => CanShowPackless && !SelectedOnly &&
            (ShowPackless ?? !string.IsNullOrWhiteSpace(Query));
        internal Filter OnlyAssigned(bool on) => this with { SelectedOnly = on, ShowPackless = null };
        internal Filter WithPackless(bool on) => this with { ShowPackless = on, SelectedOnly = false };
    }

    internal readonly record struct Disclosure(string Race, int Count, bool Open)
    {
        internal string Caption => (Open ? "US.Panel.Collapse" : "US.Panel.Variants").Translate(Count);
    }

    // Directory rows have no address. A real pair keeps its own address even if
    // the same xenotype is also shown under a different race in the directory.
    internal readonly record struct Row(SettingsDomain? Domain, SettingsPack? Pack, SettingsDefinition? Definition)
    {
        internal SettingsDefinition? Baseline { get; init; }
        internal Disclosure? Fold { get; init; }
        internal bool Nested { get; init; }
        internal string Label => Baseline != null
            ? Baseline.Label + " · " + Definition!.Label : Domain?.Label ?? Definition!.Label;
        internal string Kind => Definition == null ? ("US.Panel.Kind." + Domain!.Target.Kind).Translate().ToString()
            : FieldText.DefinitionKind(Definition);
        internal string Identity => Kind + " · " + Definition!.DefName +
            (Baseline == null ? "" : " / " + Baseline.DefName);
        internal string Source => FieldText.DefinitionSource(Definition!) +
            (Baseline == null ? "" : " · " + FieldText.DefinitionSource(Baseline));
        internal string? Parent => Domain == null ? Definition!.RaceGroup
            : Domain.Target.Child.Length == 0 ? null : Domain.Target.DefName;
        internal (SettingsKind Kind, string Root, bool Standalone) GroupKey =>
            (Domain?.Target.Kind ?? SettingsKind.Pawn, Parent ?? Domain?.Target.DefName ?? Definition!.DefName,
                Domain == null && Definition!.IsXenotype && Parent == null);
        internal string Variant => Domain?.Target.Child ?? Definition!.DefName;
    }

    // Paging counts a whole group once. Folding affects presentation, never the
    // number of matched pairs, selected checkmarks or duplicate labels.
    internal sealed record Group(Row[] Heads, Row[]? Children = null)
    {
        internal IEnumerable<Row> All => Children == null ? Heads : Heads.Concat(Children);
        internal IEnumerable<Row> Visible => Heads[0].Fold is { Open: true } ? All : Heads;
        internal int Priority(int withoutPack) => Heads[0].Pack is { } pack ? pack.Available ? 1 : 2 : withoutPack;
    }

    private readonly HashSet<(SettingsTarget, string)> selected = new();
    private readonly HashSet<(string, string?)> duplicates = new();
    private readonly Dictionary<string, bool> open = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> searchOpen = new(StringComparer.Ordinal);
    private IReadOnlyList<SettingsDomain>? inventory;
    private IReadOnlyList<SettingsDefinition>? roster;
    private bool refreshed, folded;
    internal Filter Current { get; private set; } = new("");
    internal IReadOnlyList<Group> Groups { get; private set; } = Array.Empty<Group>();
    internal int PairCount { get; private set; }
    internal int AssignedCount { get; private set; }
    internal int UnpairedCount { get; private set; }
    internal bool Duplicate(SettingsDomain domain, SettingsPack? pack) => duplicates.Contains((domain.Label, pack?.Label));

    internal void Change(Filter next)
    {
        if (next.Query != Current.Query) searchOpen.Clear();
        Current = next.ShowPackless == false && string.IsNullOrWhiteSpace(next.Query)
            ? next with { ShowPackless = null } : next;
        refreshed = true;
    }

    internal void Toggle(Disclosure fold)
    {
        var choices = string.IsNullOrWhiteSpace(Current.Query) ? open : searchOpen;
        choices[fold.Race] = !fold.Open;
        folded = true;
    }

    internal void Update(SettingsSnapshot state)
    {
        var domains = state.Domains;
        if (ReferenceEquals(inventory, domains) && ReferenceEquals(roster, state.PawnDefinitions) && !refreshed && !folded) return;
        // Keep membership pinned while changing a checkbox or unfolding a family.
        if (inventory == null || refreshed)
        {
            selected.Clear();
            if (Current.SelectedOnly)
                foreach (var domain in domains)
                    foreach (var pack in domain.Packs)
                        if (pack.Selected) selected.Add((domain.Target, pack.Key));
        }

        string query = Current.Query.Trim();
        var candidates = Candidates(state).Where(r => !Current.SelectedOnly ||
            r.Pack != null && selected.Contains((r.Domain!.Target, r.Pack.Key)));
        if (Current.ByPack)
        {
            Groups = candidates.Where(r => r.Pack != null && Matches(r, query))
                .OrderBy(r => r.Pack!.Label, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(r => r.Pack!.Key, StringComparer.Ordinal)
                .Select(row => new Group(new[] { row })).ToArray();
        }
        else
        {
            // Order the roots, not the flattened rows. A long family never strands
            // a child on another page. Opening the directory promotes new roots.
            int withoutPack = Current.ShowPackless == true ? 0 : 3;
            Groups = candidates.GroupBy(r => r.GroupKey)
                .Select(family => MatchGroup(family.Key.Root, family, query))
                .OfType<Group>().OrderBy(g => g.Priority(withoutPack)).ToArray();
        }
        var matches = Groups.SelectMany(g => g.All).ToArray();
        duplicates.Clear();
        foreach (var group in matches.Where(r => r.Domain != null).GroupBy(r => (r.Domain!.Label, r.Pack?.Label)))
            if (group.Count() > 1) duplicates.Add(group.Key);
        // The heading retained for a child-only search is context, not another hit.
        if (query.Length > 0) matches = matches.Where(r => Matches(r, query)).ToArray();
        PairCount = matches.Count(r => r.Pack != null);
        AssignedCount = matches.Count(r => r.Pack?.Selected == true);
        UnpairedCount = matches.Length - PairCount;
        inventory = domains;
        roster = state.PawnDefinitions;
        refreshed = folded = false;
    }

    private Group? MatchGroup(string name, IEnumerable<Row> family, string query)
    {
        var heads = family.Where(r => r.Parent == null).OrderByDescending(r => r.Pack?.Available).ToArray();
        var rows = heads.Where(r => (r.Pack != null || Current.IncludePackless) && Matches(r, query)).ToArray();
        // Opening a known race is itself an explicit request to see its variants.
        // It does not turn on unrelated unpaired definitions in the rest of the list.
        bool browse = Current.IncludePackless || query.Length == 0 && !Current.SelectedOnly && rows.Length > 0;
        var children = family.Where(r => r.Parent != null && (r.Pack != null || browse)).ToArray();
        var hits = query.Length == 0 ? children : children.Where(r => Matches(r, query)).ToArray();
        if (rows.Length == 0)
        {
            if (hits.Length == 0) return null;
            // Keep the actual parent for context, except under an explicit
            // pack-only filter. A child domain already names its race.
            if (heads.Length == 0 || Current.SelectedOnly || Current.ShowPackless == false)
                return new Group(hits);
            rows = heads;
        }

        if (hits.Length > 0) children = hits;
        else if (!rows.Any(r => Matches(r with { Pack = null }, query))) return new Group(rows);
        if (children.Length == 0) return new Group(rows);
        bool reveal = query.Length > 0 && hits.Length > 0 || children.Any(r => r.Pack != null);
        var choices = query.Length == 0 ? open : searchOpen;
        bool expanded = choices.GetValueOrDefault(name, reveal);
        int count = children.Select(c => c.Variant).Distinct(StringComparer.Ordinal).Count();
        rows[0] = rows[0] with { Fold = new(name, count, expanded) };
        return new Group(rows, children.Select(c => c with { Nested = true }).ToArray());
    }

    private static bool Matches(Row row, string query)
    {
        if (query.Length == 0) return true;
        bool Match(string s) => s.Contains(query, StringComparison.OrdinalIgnoreCase);
        bool Definition(SettingsDefinition d) => Match(d.Label) || Match(d.DefName) || Match(d.Source)
            || Match(d.PackageId) || Match(FieldText.DefinitionKind(d));
        return row.Domain is { } domain && (Match(domain.Label) || Match(domain.Target.DefName) || Match(domain.Target.Child))
            || row.Definition != null && Definition(row.Definition) || row.Baseline != null && Definition(row.Baseline)
            || row.Pack is { } pack && (Match(pack.Label) || Match(pack.Key) || Match(pack.Author) || Match(pack.Source));
    }

    private IEnumerable<Row> Candidates(SettingsSnapshot state)
    {
        var definitions = new Dictionary<(bool Xenotype, string Name), SettingsDefinition>();
        foreach (var d in state.PawnDefinitions) definitions.TryAdd((d.IsXenotype, d.DefName), d);
        var represented = new HashSet<(string Race, string Child)>();
        foreach (var domain in state.Domains)
            if (domain.Target.Kind == SettingsKind.Pawn)
                represented.Add((domain.Target.DefName, domain.Target.Child));

        // Merge only the display. An actual Human/Baseliner selection needs its
        // own row and command; it can never become the Human race assignment.
        var baseline = Current.ByPack ? null : definitions.Values.FirstOrDefault(d => d.IsBaseliner && d.RaceGroup != null &&
            !represented.Contains((d.RaceGroup, d.DefName)));
        foreach (var domain in state.Domains)
        {
            var target = domain.Target;
            if (Current.Kind.HasValue && target.Kind != Current.Kind) continue;
            SettingsDefinition? definition = null;
            if (target.Kind == SettingsKind.Pawn)
            {
                bool child = target.Child.Length != 0;
                definitions.TryGetValue((child, child ? target.Child : target.DefName), out definition);
            }
            var row = new Row(domain, null, definition) { Baseline = definition?.IsHuman == true ? baseline : null };
            if (domain.Packs.Count == 0 && (definition != null || domain.Editable || !string.IsNullOrWhiteSpace(Current.Query)))
                yield return row;
            foreach (var pack in domain.Packs) yield return row with { Pack = pack };
        }

        if (!Current.CanShowPackless || Current.SelectedOnly) yield break;
        foreach (var d in definitions.Values.OrderBy(d => d.IsXenotype ? 3 : d.IsHuman ? 0 : d.IsHar ? 1 : 2)
                     .ThenBy(d => d.DefName, StringComparer.Ordinal))
        {
            if (d == baseline) continue;
            bool paired = d.IsXenotype
                ? d.RaceGroup != null ? represented.Contains((d.RaceGroup, d.DefName)) : represented.Any(p => p.Child == d.DefName)
                : represented.Contains((d.DefName, ""));
            if (!paired) yield return new Row(null, null, d) { Baseline = d.IsHuman ? baseline : null };
        }
    }
}
