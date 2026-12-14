using System;
using System.Collections.Generic;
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

        foreach (var entry in xenotypes)
        {
            var child = DefDatabase<XenotypeDef>.GetNamedSilentFail(entry.DefName);
            if (child == null) continue;
            // Vanilla variants stay with Human even when a mod also generates them.
            var parent = entry.Source is UsRaceSourceKind.Core or UsRaceSourceKind.OfficialDlc
                ? ThingDefOf.Human : generated.GetValueOrDefault(child);
            if (parent != null && roots.Contains(parent)) groups[entry.DefName] = parent.defName;
        }
        return groups;
    }

    // Null marks conflicting declarations; the next occurrence cannot break a tie.
    private static void Associate(Dictionary<XenotypeDef, ThingDef?> index, XenotypeDef child, ThingDef race)
    {
        if (!index.TryAdd(child, race) && index[child] != race) index[child] = null;
    }
}
