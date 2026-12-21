using System;
using System.Collections.Generic;
using System.Linq;
using UniversalSqueaker.Responses;
using Verse;

namespace UniversalSqueaker;

/// <summary>Read-side pack labels/attribution from the same admitted normalized audio input.</summary>
internal static class VoicePackDirectory
{
    internal static IReadOnlyList<VoicePackInfo> Directory { get; private set; } = Array.Empty<VoicePackInfo>();
#if US_SPLIT_KERNEL
    internal static IEnumerable<VoicePackInfo> ForAssignments(SqueakXenotypeCatalogSnapshot catalog)
        => catalog.PackByKey.Values.Concat(Directory.Where(p =>
            p.scope is SqueakVoicePackScope.Thing or SqueakVoicePackScope.WorldObject));
#endif
    internal static void Refresh(IReadOnlyList<AudioCandidate> inputs) => RefreshWithAdmissions(inputs, null);
    // F-03/GAME-02: distinct method name preserves reflection GetMethod("Refresh") without ambiguity;
    // with admitted declarations supplied, a valid pack keeps its directory entry even when all entries are disabled.
    internal static void RefreshWithAdmissions(IReadOnlyList<AudioCandidate> inputs, IReadOnlyList<Authoring.AudioInputBuilder.AdmittedVoicePack>? admittedPacks)
    {
        var result = new List<VoicePackInfo>();
        Dictionary<string, Authoring.AudioInputBuilder.AdmittedVoicePack>? admittedByKey = admittedPacks == null
            ? null
            : admittedPacks.GroupBy(x => x.SelectionKey).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var entriesByKey = inputs.ToLookup(x => x.PackKey, StringComparer.Ordinal);
        foreach (var declaration in DefDatabase<UsVoicePackDef>.AllDefsListForReading)
        {
#if US_SPLIT_KERNEL
            if (!ContributionAccess.Allows(declaration)) continue;
#endif
            string key = UsPackageIdentity.Of(declaration.modContentPack) + ":" + declaration.defName;
            var entries = entriesByKey[key].ToArray();
            if (admittedByKey != null)
            {
                if (!admittedByKey.TryGetValue(key, out var admitted) || admitted.Domain.Family == "NonPawn") continue;
                bool pawn = admitted.Domain.Family == "Pawn";
                result.Add(new VoicePackInfo
                {
                    defName = declaration.defName, label = declaration.label, description = declaration.description,
                    modContentPack = declaration.modContentPack, weight = (float)admitted.Weight,
                    scope = admitted.Domain.Family switch
                    {
                        "Thing" => SqueakVoicePackScope.Thing,
                        "WorldObject" => SqueakVoicePackScope.WorldObject,
                        _ => admitted.Domain.Child == "" ? SqueakVoicePackScope.Race : SqueakVoicePackScope.Xenotype
                    },
                    raceDefName = pawn ? admitted.Domain.Target : "",
                    targetDefName = pawn ? admitted.Domain.Child : admitted.Domain.Target,
                    Entries = Array.AsReadOnly(entries)
                });
                continue;
            }
            if (entries.Length == 0 || entries[0].Family != SubjectFamily.PawnRace) continue;
            var first = entries[0];
            result.Add(new VoicePackInfo
            {
                defName = declaration.defName, label = declaration.label, description = declaration.description,
                modContentPack = declaration.modContentPack, weight = (float)first.PackWeight,
                scope = first.ChildDomain == "" ? SqueakVoicePackScope.Race : SqueakVoicePackScope.Xenotype,
                raceDefName = first.Domain, targetDefName = first.ChildDomain, Entries = Array.AsReadOnly(entries)
            });
        }
        Directory = result.AsReadOnly();
#if US_SPLIT_KERNEL
        HostPackSelection.Index(Directory);
#endif
    }
}
