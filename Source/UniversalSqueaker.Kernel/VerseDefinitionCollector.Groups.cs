using System;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using Verse;

namespace UniversalSqueaker;

public static partial class VerseDefinitionCollector
{
    // Reverse the final, patched definitions once. XenotypeDef has no race field;
    // an implicit Baseliner chance is not a declaration by every pawn kind.
    private static Dictionary<string, string> XenotypeGroups(
        List<UsRaceIdentity> races, List<UsXenotypeIdentity> xenotypes)
    {
        var groups = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!ModsConfig.BiotechActive) return groups;

        var roots = new HashSet<ThingDef>();
        foreach (var race in races)
            if ((race.IsHumanlike || race.IsHuman) &&
                DefDatabase<ThingDef>.GetNamedSilentFail(race.DefName) is { } root)
                roots.Add(root);

        var generated = new Dictionary<XenotypeDef, ThingDef?>();
        void CollectSet(ThingDef? race, XenotypeSet? set)
        {
            if (race == null || !roots.Contains(race) || set == null) return;
            for (int i = 0; i < set.Count; i++)
                if (set[i] is { chance: > 0, xenotype: { } child })
                    Associate(generated, child, race);
        }

        foreach (var kind in DefDatabase<PawnKindDef>.AllDefs)
            CollectSet(kind.race, kind.xenotypeSet);
        foreach (var faction in DefDatabase<FactionDef>.AllDefs)
            if (faction.basicMemberKind is { useFactionXenotypes: true } member)
                CollectSet(member.race, faction.xenotypeSet);

        Dictionary<XenotypeDef, ThingDef?>? restricted = null;
        foreach (var entry in xenotypes)
        {
            var child = DefDatabase<XenotypeDef>.GetNamedSilentFail(entry.DefName);
            if (child == null) continue;
            // Vanilla variants stay with Human even when a mod also generates them.
            ThingDef? parent;
            if (entry.Source is UsRaceSourceKind.Core or UsRaceSourceKind.OfficialDlc)
                parent = ThingDefOf.Human;
            else if (!generated.TryGetValue(child, out parent) && entry.Source == UsRaceSourceKind.ThirdParty)
            {
                // A conflict is a present key with a null value, not a missing link.
                restricted ??= RestrictedGroups(roots);
                restricted.TryGetValue(child, out parent);
            }
            if (parent != null && roots.Contains(parent)) groups[entry.DefName] = parent.defName;
        }
        return groups;
    }

    // HAR is optional. Read public data on already loaded races, never invoke
    // generation or ask which races could use every xenotype in the game.
    private static Dictionary<XenotypeDef, ThingDef?> RestrictedGroups(HashSet<ThingDef> roots)
    {
        static object? Read(object? owner, string field) => owner?.GetType()
            .GetField(field, BindingFlags.Public | BindingFlags.Instance)?.GetValue(owner);

        var result = new Dictionary<XenotypeDef, ThingDef?>();
        foreach (var race in roots)
        {
            if (!IsHarType(race.GetType())) continue;
            var rules = Read(Read(race, "alienRace"), "raceRestriction");
            if (Read(rules, "onlyUseRaceRestrictedXenotypes") is not true ||
                Read(rules, "blackXenotypeList") is not List<XenotypeDef> excluded) continue;

            void Add(string field)
            {
                if (Read(rules, field) is not List<XenotypeDef> entries) return;
                foreach (var child in entries)
                    if (child != null && !excluded.Contains(child)) Associate(result, child, race);
            }

            Add("xenotypeList");
            Add("whiteXenotypeList");
        }
        return result;
    }

    // Null marks conflicting declarations; the next occurrence cannot break a tie.
    private static void Associate(Dictionary<XenotypeDef, ThingDef?> index, XenotypeDef child, ThingDef race)
    {
        if (!index.TryAdd(child, race) && index[child] != race) index[child] = null;
    }
}
