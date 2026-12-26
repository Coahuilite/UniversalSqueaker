using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace UniversalSqueaker;

/// <summary>Find unassigned targets without opening an editor or selecting a pack.</summary>
public static class SqueakAudioPoolNotificationService
{
    private static bool shownThisProcess;

    public static IReadOnlyList<SqueakVoicePackDomainStatus> GetDomainStatuses(GameSettings settings, SqueakXenotypeCatalogSnapshot catalog)
    {
        List<SqueakVoicePackDomainStatus> result = new();
        if (settings.RuntimeDomain is not { } runtime) return result;
        foreach (string race in catalog.RaceDefNames)
            if (runtime.OwnsTarget("Pawn", "", race, ""))
                result.Add(settings.GetVoicePackSelectionStatus(SqueakVoicePackScope.Race, race));
        if (ModsConfig.BiotechActive)
        {
            HashSet<string> seen = new(StringComparer.Ordinal);
            foreach (KeyValuePair<string, IReadOnlyList<VoicePackInfo>> pair in catalog.XenotypePacksByDefName)
            {
                foreach (VoicePackInfo pack in pair.Value)
                {
                    if (pack == null || string.IsNullOrEmpty(pack.raceDefName) || string.IsNullOrEmpty(pair.Key)
                        || !pack.TryGetPackKey(out var key) || !runtime.OwnsPack(key)) continue;
                    string identity = pack.raceDefName + "\n" + pair.Key;
                    if (!seen.Add(identity)) continue;
                    result.Add(settings.GetVoicePackSelectionStatus(SqueakVoicePackScope.Xenotype, pack.raceDefName, pair.Key));
                }
            }
        }
        return result;
    }

    internal static bool SuggestAssignment(GameSettings settings, SqueakXenotypeCatalogSnapshot catalog)
        => settings.enabled
           && settings.globalVolumeFactor > 0f && Unassigned(settings, catalog).Any();

    private static IEnumerable<(SqueakVoicePackScope Scope, string Race, string Target)> Unassigned(
        GameSettings settings, SqueakXenotypeCatalogSnapshot catalog)
    {
        if (settings.RuntimeDomain is not { } runtime) yield break;
        var packs = VoicePackDirectory.ForAssignments(catalog)
            .Where(p => p.TryGetPackKey(out var key) && runtime.OwnsPack(key));
        // This notice describes an unassigned target, not each unchecked alternative.
        foreach (var group in packs.GroupBy(p => (p.scope, p.raceDefName, p.targetDefName)))
        {
            var (scope, race, target) = group.Key;
            if (scope == SqueakVoicePackScope.Xenotype && !ModsConfig.BiotechActive) continue;
            if (scope == SqueakVoicePackScope.Xenotype && !catalog.XenotypeByDefName.ContainsKey(target)) continue;
            if (!group.Any(p => p.HasBoundSounds)) continue;
            var row = settings.voicePackSelections?.LastOrDefault(x =>
                scope is SqueakVoicePackScope.Thing or SqueakVoicePackScope.WorldObject
                    ? x.scope == scope && x.objectDefName == target && x.raceDefName == "" && x.xenotypeDefName == ""
                    : VoicePackSelectionRecord.SameDomain(x, scope, race, target));
            // An empty saved set is the player's choice. Only a missing row or stale
            // references with no installed alternative still need an assignment.
            if (row != null && (row.enabledPackKeys.Count == 0 || group.Any(p => p.TryGetPackKey(out var key)
                    && row.enabledPackKeys.Contains(key, StringComparer.Ordinal)))) continue;
            yield return group.Key;
        }
    }

    public static void EvaluateAndMaybeShow(GameSettings settings, SqueakXenotypeCatalogSnapshot catalog)
    {
        if (shownThisProcess) return;
        List<string> missing = new();
        foreach (var (scope, race, target) in Unassigned(settings, catalog))
        {
            if (scope == SqueakVoicePackScope.Race)
                missing.Add("US.Notice.RaceDomain".Translate() + " " + race);
            else if (scope == SqueakVoicePackScope.Xenotype)
            {
                string label = catalog.XenotypeByDefName.TryGetValue(target, out var child)
                    ? child.LabelCap + " (" + target + ")"
                    : target + " (" + "US.Notice.TargetUnavailable".Translate() + ")";
                missing.Add(race + " / " + label);
            }
            else missing.Add(("US.Panel.Kind." + scope).Translate() + " · " + target);
        }
        if (missing.Count == 0) return;
        Messages.Message("US.Notice.AudioPool.Body".Translate() + "\n• " + string.Join("\n• ", missing), MessageTypeDefOf.SilentInput, false);
        shownThisProcess = true;
    }
}
