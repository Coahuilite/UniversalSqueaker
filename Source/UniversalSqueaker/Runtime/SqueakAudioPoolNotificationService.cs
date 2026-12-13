using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace UniversalSqueaker;

/// <summary>One-process notification API for selectable VoicePack domains. UI can render returned state
/// without legacy pool schema; the startup hint is a plain player message until the componentized UI lands.</summary>
public static class SqueakAudioPoolNotificationService
{
    private static bool shownThisProcess;

    public static IReadOnlyList<SqueakVoicePackDomainStatus> GetDomainStatuses(GameSettings settings, SqueakXenotypeCatalogSnapshot catalog)
    {
        List<SqueakVoicePackDomainStatus> result = new();
        foreach (string race in catalog.RaceDefNames)
            result.Add(settings.GetVoicePackSelectionStatus(SqueakVoicePackScope.Race, race));
        if (ModsConfig.BiotechActive)
        {
            HashSet<string> seen = new(StringComparer.Ordinal);
            foreach (KeyValuePair<string, IReadOnlyList<VoicePackInfo>> pair in catalog.XenotypePacksByDefName)
            {
                foreach (VoicePackInfo pack in pair.Value)
                {
                    if (pack == null || string.IsNullOrEmpty(pack.raceDefName) || string.IsNullOrEmpty(pair.Key)) continue;
                    string identity = pack.raceDefName + "\n" + pair.Key;
                    if (!seen.Add(identity)) continue;
                    result.Add(settings.GetVoicePackSelectionStatus(SqueakVoicePackScope.Xenotype, pack.raceDefName, pair.Key));
                }
            }
        }
        return result;
    }

    public static void EvaluateAndMaybeShow(GameSettings settings, SqueakXenotypeCatalogSnapshot catalog)
    {
        if (shownThisProcess) return;
        List<string> missing = new();
#if US_SPLIT_KERNEL
        var packs = VoicePackDirectory.ForAssignments(catalog);
#else
        var packs = catalog.PackByKey.Values;
#endif
        // This notice describes an unassigned target, not each unchecked alternative.
        foreach (var group in packs.GroupBy(p => (p.scope, p.raceDefName, p.targetDefName)))
        {
            var (scope, race, target) = group.Key;
            if (scope == SqueakVoicePackScope.Xenotype && !ModsConfig.BiotechActive) continue;
            if (!group.Any(p => p.Entries.Count != 0)) continue;
            var row = settings.voicePackSelections?.LastOrDefault(x =>
                scope is SqueakVoicePackScope.Thing or SqueakVoicePackScope.WorldObject
                    ? x.scope == scope && x.objectDefName == target && x.raceDefName == "" && x.xenotypeDefName == ""
                    : VoicePackSelectionRecord.SameDomain(x, scope, race, target));
            if (row != null && group.Any(p => p.TryGetPackKey(out var key)
                    && row.enabledPackKeys.Contains(key, StringComparer.Ordinal))) continue;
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
