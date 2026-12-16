using System;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace UniversalSqueaker.UI;

// An assignment's address is the target plus the pack key. Browsing definitions
// cannot create a domain, write a selection or choose an editing target.
internal sealed class Assignments
{
    internal enum Issue { None, MissingPack, UnloadedTarget }

    internal readonly record struct Filter(string Query = "", SettingsKind? Kind = null,
        bool? Assigned = null, Issue Problem = Issue.None, bool ByPack = false, bool? ShowPackless = null)
    {
        internal bool Searching => !string.IsNullOrWhiteSpace(Query);
        internal bool Missing => Problem == Issue.MissingPack;
        internal bool Unloaded => Problem == Issue.UnloadedTarget;
        internal bool Narrowed => Kind != null || Assigned.HasValue || Problem != Issue.None || ShowPackless.HasValue;
        internal bool CanShowPackless => !ByPack && Kind is null or SettingsKind.Pawn && Assigned == null && Problem == Issue.None;
        internal bool IncludePackless => CanShowPackless && (ShowPackless ?? Searching);
        internal Filter TogglePackless() => this with { ShowPackless = ShowPackless.HasValue ? null : !Searching };
        internal Filter ToggleStatus(bool value) => this with
        {
            Assigned = Assigned == value ? null : value,
            Problem = value ? Problem : Issue.None
        };
        internal Filter ToggleIssue(Issue value) => this with
        {
            Problem = Problem == value ? Issue.None : value,
            Assigned = Assigned == false ? null : Assigned
        };
        internal Filter NextKind() => this with { Kind = Kind switch
        {
            null => SettingsKind.Pawn, SettingsKind.Pawn => SettingsKind.Thing,
            SettingsKind.Thing => SettingsKind.WorldObject, _ => null
        }};
        internal string KindLabel => (Kind is { } kind ? "US.Panel.Kind." + kind : "US.Panel.AllKinds").Translate();
        internal string PacklessLabel => (ShowPackless == false ? "US.Panel.WithPacks" : "US.Panel.ShowPackless").Translate();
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
        internal bool Continuation { get; init; }
        internal bool Hit { get; init; }
        internal bool Recovery { get; init; }
        internal string? Reason { get; init; }
        internal bool PackMatch { get; init; }
        internal string MatchNote => !Hit || Continuation && !PackMatch ? "" : Reason ?? "";
        internal bool Alternative => Pack != null && !Hit;
        internal bool Unloaded => Domain is { TargetUnloaded: true } && Pack is { Selected: true };
        internal bool CanRemove => Pack is { Missing: true } || Unloaded;
        internal SettingsCommand Removal => Unloaded
            ? new ForgetUnloadedAssignment(Domain!.Target, Pack!.Key)
            : new RemoveMissingPack(Domain!.Target, Pack!.Key);
        internal string PackLabel
        {
            get
            {
                if (Pack == null) return Status;
                if (!CanRemove) return Pack.Label;
                // Prefer the distinguishing Def name to a shared package prefix.
                int split = Pack.Key.LastIndexOf(':');
                return split > 0 && split + 1 < Pack.Key.Length ? Pack.Key[(split + 1)..] : Pack.Key;
            }
        }
        internal string Status => (Unloaded ? "US.Panel.Unloaded"
            : Domain is { Dormant: true } ? "US.Panel.Dormant" : Pack switch
        {
            { Missing: true } => "US.Panel.Missing",
            { Available: false } => "US.Panel.RetainedKey",
            { HasBoundSounds: false } => "US.Panel.NoBoundEntries",
            { Selected: true } => "US.Panel.Assigned",
            null => "US.Native.NoPack",
            _ => "US.Native.Unassigned"
        }).Translate();
        internal string Label => Baseline != null
            ? Baseline.Label + " · " + Definition!.Label : Domain?.Label ?? Definition!.Label;
        internal string Kind => Definition == null ? ("US.Panel.Kind." + Domain!.Target.Kind).Translate().ToString()
            : FieldText.DefinitionKind(Definition);
        internal string Identity => Kind + " · " + (Domain != null ? FieldText.Id(Domain.Target) : Definition!.DefName)
            + (Baseline == null ? "" : " / " + Baseline.DefName);
        internal string Source => Definition == null ? "" : FieldText.DefinitionSource(Definition) +
            (Baseline == null ? "" : " · " + FieldText.DefinitionSource(Baseline));
        internal string Confirmation => (Unloaded ? "US.Panel.ForgetNote" : "US.Panel.RemoveNote").Translate()
            + "\n\n" + (Label == FieldText.Id(Domain!.Target) ? "" : Label + " · ")
            + ("US.Panel.Kind." + Domain.Target.Kind).Translate() + " · " + FieldText.Id(Domain.Target) + "\n" + Pack!.Key;
        internal string? Parent => Domain == null ? Definition!.RaceGroup
            : Domain.Target.Child.Length == 0 ? null : Domain.Target.DefName;
        internal (SettingsKind Kind, string Root, bool Standalone) GroupKey =>
            (Domain?.Target.Kind ?? SettingsKind.Pawn, Parent ?? Domain?.Target.DefName ?? Definition!.DefName,
                Domain == null && Definition!.IsXenotype && Parent == null);
    }

    private sealed record Group(Row[] Heads, Row[] Children)
    {
        internal IEnumerable<Row> All => Heads.Concat(Children);
        internal IEnumerable<Row> Visible => Heads[^1].Fold is { Open: true } ? All : Heads;
        internal int Priority(int withoutPack) => Heads[0].Pack is { } pack ? pack.Available ? 1 : 2 : withoutPack;
    }

    // Pin only the membership of a status filter, never a checkmark or an edit.
    private readonly HashSet<(SettingsTarget, string)> status = new();
    private readonly HashSet<SettingsTarget> removed = new();
    private readonly Dictionary<string, bool> open = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> searchOpen = new(StringComparer.Ordinal);
    private IReadOnlyList<SettingsDomain>? inventory;
    private IReadOnlyList<SettingsDefinition>? roster;
    private bool refreshed, folded;
    internal Filter Current { get; private set; } = new("");
    internal IReadOnlyList<Row> Rows { get; private set; } = Array.Empty<Row>();
    internal int PairCount { get; private set; }
    internal int AssignedCount { get; private set; }
    internal int RetainedCount { get; private set; }
    internal int UnpairedCount { get; private set; }
    internal int MissingCount { get; private set; }
    internal int UnloadedCount { get; private set; }
    internal string MissingLabel => "US.Panel.PackMissing".Translate(MissingCount);
    internal string UnloadedLabel => "US.Panel.TargetUnloaded".Translate(UnloadedCount);
    internal string Summary
    {
        get
        {
            if (Current.Searching || Current.Problem != Issue.None)
            {
                if (PairCount == 0 && UnpairedCount == 0 && removed.Count != 0)
                    return "US.Panel.NoMatchAfterRemoval".Translate();
                return "US.Panel.Matches".Translate(PairCount + UnpairedCount);
            }
            if (RetainedCount != 0) return "US.Panel.ActiveRetained".Translate(AssignedCount, RetainedCount);
            return PairCount == 0 && UnpairedCount != 0
                ? "US.Panel.PacklessCount".Translate(UnpairedCount)
                : "US.Native.AssignedCount".Translate(AssignedCount, PairCount);
        }
    }

    internal void Change(Filter next)
    {
        if (next.Query != Current.Query) searchOpen.Clear();
        if (next != (Current with { ByPack = next.ByPack })) removed.Clear();
        Current = next;
        refreshed = true;
    }

    // Keep the replacement route only for a successful, explicit removal. It is
    // not a match, an assignment or a request to clear the player's filters.
    internal void Removed(RemoveMissingPack command, SettingsSnapshot after)
    {
        var domain = after.Domains.FirstOrDefault(d => d.Target == command.Target);
        if (domain != null && domain.Packs.Any(p => p.Available) && domain.Packs.All(p => p.Key != command.Key))
            removed.Add(command.Target);
    }

    internal void Toggle(Disclosure fold)
    {
        var choices = Current.Searching ? searchOpen : open;
        choices[fold.Race] = !fold.Open;
        folded = true;
    }

    internal void Update(SettingsSnapshot state)
    {
        var domains = state.Domains;
        if (ReferenceEquals(inventory, domains) && ReferenceEquals(roster, state.PawnDefinitions) && !refreshed && !folded) return;
        if (inventory == null || refreshed)
        {
            status.Clear();
            if (Current.Assigned is { } selected)
                foreach (var domain in domains)
                    foreach (var pack in domain.Packs)
                        if (pack.Selected == selected) status.Add((domain.Target, pack.Key));
        }

        string query = Current.Query.Trim();
        var candidates = Candidates(state);
        PairCount = AssignedCount = RetainedCount = UnpairedCount = MissingCount = UnloadedCount = 0;
        if (Current.ByPack)
        {
            var pairs = candidates.SelectMany(row => MatchObject(row, query, false))
                .OrderBy(r => r.Pack?.Label, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(r => r.Pack?.Key, StringComparer.Ordinal).ToArray();
            Rows = pairs;
            Count(pairs);
        }
        else
        {
            int withoutPack = Current.ShowPackless == true && Current.CanShowPackless ? 0 : 3;
            var groups = candidates.GroupBy(r => r.GroupKey)
                .Select(family => MatchGroup(family.Key.Root, family, query))
                .OfType<Group>().OrderBy(g => g.Priority(withoutPack)).ToArray();
            Rows = groups.SelectMany(g => g.Visible).ToArray();
            Count(groups.SelectMany(g => g.All));
        }
        inventory = domains;
        roster = state.PawnDefinitions;
        refreshed = folded = false;
    }

    private void Count(IEnumerable<Row> rows)
    {
        foreach (var row in rows)
        {
            if (!row.Hit) continue;
            if (row.Pack == null) UnpairedCount++;
            else
            {
                PairCount++;
                if (row.Pack.Selected && row.Pack.Available) AssignedCount++;
                if (row.Pack.Selected && !row.Pack.Available) RetainedCount++;
            }
        }
    }

    private Group? MatchGroup(string name, IEnumerable<Row> family, string query)
    {
        var root = family.FirstOrDefault(r => r.Parent == null);
        bool hasRoot = root.Domain != null || root.Definition != null;
        var heads = hasRoot ? MatchObject(root, query, Current.IncludePackless) : [];
        // Opening a known race may reveal its own packless children without
        // promoting every definition in the catalog.
        bool browse = Current.IncludePackless || Current.CanShowPackless && query.Length == 0 && heads.Length != 0;
        var variants = family.Where(r => r.Parent != null).ToArray();
        var children = variants.SelectMany(row => MatchObject(row, query, browse)).ToArray();
        if (heads.Length == 0)
        {
            if (children.Length == 0) return null;
            if (!hasRoot) return new Group(children, []);
            heads = Context(root);
        }
        bool reveal = children.Length != 0 && (query.Length != 0 || children.Any(r => r.Pack != null));
        if (children.Length == 0 && query.Length > 0 && Current.IncludePackless && MatchTarget(root, query) != null)
            children = variants.SelectMany(Context).ToArray();
        if (children.Length == 0) return new Group(heads, []);

        var choices = query.Length == 0 ? open : searchOpen;
        bool expanded = choices.GetValueOrDefault(name, reveal);
        // The disclosure sits beside the last pack, directly above the children.
        heads[^1] = heads[^1] with { Fold = new(name, children.Count(r => !r.Continuation), expanded) };
        return new Group(heads, children.Select(c => c with { Nested = true }).ToArray());
    }

    private static Row[] Context(Row row) => row.Domain is { Packs.Count: > 0 } domain
        ? domain.Packs.Select((p, i) => row with { Pack = p, Continuation = i > 0 }).ToArray()
        : [row];

    private Row[] MatchObject(Row row, string query, bool packless)
    {
        string? reason = MatchTarget(row, query);
        if (row.Domain is not { Packs.Count: > 0 } domain)
            return packless && reason != null ? [row with { Hit = true, Reason = reason }] : [];

        var matches = new List<Row>();
        var others = new List<SettingsPack>();
        foreach (var pack in domain.Packs)
        {
            var hit = reason ?? Find(query, pack.Label, pack.Key, pack.Author, pack.Source);
            // Counts preview the two independent recovery routes for this search
            // and target kind. Choosing either route clears "unassigned".
            bool unloaded = domain.TargetUnloaded && pack.Selected;
            if (hit != null && pack.Missing) MissingCount++;
            if (hit != null && unloaded) UnloadedCount++;
            if (Current.Assigned.HasValue && !status.Contains((domain.Target, pack.Key))
                || Current.Missing && !pack.Missing || Current.Unloaded && !unloaded) hit = null;
            if (hit != null) matches.Add(row with { Pack = pack, Hit = true, Reason = hit, PackMatch = reason == null });
            else if (!Current.ByPack && (pack.Available || pack.Selected)) others.Add(pack);
        }
        bool recover = removed.Contains(domain.Target);
        if (matches.Count == 0 && !recover) return [];
        if (Current.ByPack)
            return matches.Count == 0 ? [row with { Recovery = true }] : matches.ToArray();

        // Match the object through an exact pair first, then show its alternatives.
        // Status filters alone keep their pinned set. An orphan needs a way out
        // even when the selected-only filter would otherwise hide the replacement.
        bool alternatives = Current.Assigned == null || query.Length > 0 || recover || matches.Any(m => m.CanRemove);
        if (alternatives) foreach (var pack in others) matches.Add(row with { Pack = pack });
        return matches.Select((item, i) => item with { Continuation = i > 0 }).ToArray();
    }

    private static string? MatchTarget(Row row, string query)
    {
        if (query.Length == 0) return "";
        static string? Definition(SettingsDefinition? d, string q) => d == null ? null :
            Find(q, d.Label, d.DefName, d.Source, d.PackageId, FieldText.DefinitionKind(d));
        return (row.Domain is { } domain ? Find(query, domain.Label, domain.Target.DefName, domain.Target.Child) : null)
            ?? Definition(row.Definition, query) ?? Definition(row.Baseline, query);
    }

    private static string? Find(string query, params string[] values) =>
        values.FirstOrDefault(s => s.Contains(query, StringComparison.OrdinalIgnoreCase));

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
            yield return row;
        }

        if (Current.ByPack || Current.Kind is SettingsKind.Thing or SettingsKind.WorldObject) yield break;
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
