using System;
using System.Collections.Generic;
using System.Linq;

namespace UniversalSqueaker.UI.Icespar;

// A row's address is always the target plus the pack key. Grouping changes only the order
// and heading. A filtering operation must never write a selection or choose an editing target.
internal sealed class Assignments
{
    internal readonly record struct Filter(string Query = "", SettingsKind? Kind = null,
        bool SelectedOnly = false, bool ByPack = false);
    internal readonly record struct Row(SettingsDomain Domain, SettingsPack? Pack);
    private readonly HashSet<(SettingsTarget, string)> selected = new();
    private IReadOnlyList<SettingsDomain>? inventory;
    private bool refreshed;
    private Row[] rows = Array.Empty<Row>();
    internal Filter Current { get; private set; } = new("");
    internal IReadOnlyList<Row> Rows => rows;

    internal void Change(Filter next)
    {
        Current = next;
        refreshed = true;
    }

    internal void Update(IReadOnlyList<SettingsDomain> domains)
    {
        if (ReferenceEquals(inventory, domains) && !refreshed) return;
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
        var matches = Matches(domains);
        rows = (Current.ByPack
            ? matches.OrderBy(r => r.Pack!.Label, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(r => r.Pack!.Key, StringComparer.Ordinal)
            : matches.OrderBy(r => r.Pack == null ? 2 : r.Pack.Available ? 0 : 1))
            .ToArray();
        inventory = domains;
        refreshed = false;
    }

    private IEnumerable<Row> Matches(IReadOnlyList<SettingsDomain> domains)
    {
        var filter = Current;
        string query = filter.Query.Trim();
        bool Match(string s) => s.Contains(query, StringComparison.OrdinalIgnoreCase);
        foreach (var domain in domains)
        {
            var target = domain.Target;
            if (filter.Kind.HasValue && target.Kind != filter.Kind) continue;
            bool targetMatch = Match(domain.Label) || Match(target.DefName) || Match(target.Child);
            if (!filter.ByPack && !filter.SelectedOnly && domain.Packs.Count == 0 && targetMatch)
                yield return new Row(domain, null);
            foreach (var pack in domain.Packs)
            {
                if (filter.SelectedOnly && !selected.Contains((target, pack.Key))) continue;
                if (targetMatch || Match(pack.Label) || Match(pack.Key) || Match(pack.Author) || Match(pack.Source))
                    yield return new Row(domain, pack);
            }
        }
    }
}
