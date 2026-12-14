using System;
using System.Collections.Generic;
using System.Linq;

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
    internal readonly record struct Row(SettingsDomain Domain, SettingsPack? Pack, SettingsDefinition? Definition);
    private readonly HashSet<(SettingsTarget, string)> selected = new();
    private IReadOnlyList<SettingsDomain>? inventory;
    private IReadOnlyList<SettingsDefinition>? roster;
    private bool refreshed;
    private Row[] rows = Array.Empty<Row>();
    internal Filter Current { get; private set; } = new("");
    internal IReadOnlyList<Row> Rows => rows;
    internal IReadOnlyList<SettingsDefinition> Packless { get; private set; } = Array.Empty<SettingsDefinition>();

    internal void Change(Filter next)
    {
        Current = next.ShowPackless == false && string.IsNullOrWhiteSpace(next.Query)
            ? next with { ShowPackless = null } : next;
        refreshed = true;
    }

    internal void Update(SettingsSnapshot state)
    {
        var domains = state.Domains;
        if (ReferenceEquals(inventory, domains) && ReferenceEquals(roster, state.PawnDefinitions) && !refreshed) return;
        // Only membership is pinned while editing the enabled view. Checkbox values and
        // command eligibility always come from the new readback, even after switching tabs.
        if (inventory == null || refreshed)
        {
            selected.Clear();
            if (Current.SelectedOnly)
                foreach (var domain in domains)
                    foreach (var pack in domain.Packs)
                        if (pack.Selected) selected.Add((domain.Target, pack.Key));
        }
        // Never infer a parent race from an unpaired xenotype. A declared pair owns
        // its own row; only definitions not already represented need a read-only row.
        var identities = new Dictionary<(bool Xenotype, string DefName), SettingsDefinition>();
        foreach (var definition in state.PawnDefinitions)
            identities.TryAdd((definition.IsXenotype, definition.DefName), definition);
        string query = Current.Query.Trim();
        bool Match(string s) => s.Contains(query, StringComparison.OrdinalIgnoreCase);
        bool MatchesDefinition(SettingsDefinition d) => Match(d.Label) || Match(d.DefName)
            || Match(d.Source) || Match(d.PackageId) || Match(FieldText.DefinitionKind(d));
        var matches = new List<Row>();
        foreach (var domain in domains)
        {
            var target = domain.Target;
            if (Current.Kind.HasValue && target.Kind != Current.Kind) continue;
            SettingsDefinition? definition = null;
            if (target.Kind == SettingsKind.Pawn)
            {
                bool child = target.Child.Length != 0;
                identities.TryGetValue((child, child ? target.Child : target.DefName), out definition);
            }
            bool targetMatch = Match(domain.Label) || Match(target.DefName) || Match(target.Child)
                || definition != null && MatchesDefinition(definition);
            if (domain.Packs.Count == 0 && Current.IncludePackless && targetMatch &&
                (definition != null || domain.Editable || query.Length > 0))
                matches.Add(new(domain, null, definition));
            foreach (var pack in domain.Packs)
            {
                if (Current.SelectedOnly && !selected.Contains((target, pack.Key))) continue;
                if (targetMatch || Match(pack.Label) || Match(pack.Key) || Match(pack.Author) || Match(pack.Source))
                    matches.Add(new(domain, pack, definition));
            }
        }
        if (Current.IncludePackless)
        {
            var represented = matches.Select(row => row.Definition).ToHashSet();
            Packless = identities.Values.Where(d => !represented.Contains(d) && MatchesDefinition(d))
                .OrderBy(d => d.IsXenotype ? 3 : d.IsHuman ? 0 : d.IsHar ? 1 : 2)
                .ThenBy(d => d.DefName, StringComparer.Ordinal).ToArray();
        }
        else Packless = Array.Empty<SettingsDefinition>();
        rows = (Current.ByPack
            ? matches.OrderBy(r => r.Pack!.Label, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(r => r.Pack!.Key, StringComparer.Ordinal)
            : matches.OrderBy(r => r.Pack == null ? 2 : r.Pack.Available ? 0 : 1))
            .ToArray();
        inventory = domains;
        roster = state.PawnDefinitions;
        refreshed = false;
    }
}
