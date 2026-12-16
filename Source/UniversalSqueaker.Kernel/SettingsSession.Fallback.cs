extern alias author;
using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UniversalSqueaker.Kernel;
using Verse;
using Verse.Sound;
using A = author::UniversalSqueaker;
using Store = UniversalSqueaker.SqueakFallbackProfileStore;

namespace UniversalSqueaker;

internal sealed partial class SettingsSession
{
    private IReadOnlyList<A.SettingsOption>? sounds;
    private IReadOnlyList<A.SettingsTable>? races;
    private (object Directory, BuiltInFallbackTable? Profiles) raceKey;
    private (A.SettingsTarget Target, BuiltInFallbackTable? Table) tableKey;
    private A.SettingsFallback? table;
    private bool hadFile;
    private FallbackDelta? loadedDelta;

    public IReadOnlyList<A.SettingsTable> FallbackTargets()
    {
        var key = (RaceDefinitionCatalog.Current, Store.Current);
        if (races != null && raceKey == key) return races;
        // Membership is already known. Do not open a VF1 file or bind sounds
        // for every candidate while browsing the directory.
        var existing = new HashSet<string>(Store.SupportedRaceDefNames(), StringComparer.Ordinal);
        races = Array.AsReadOnly(RaceDefinitionCatalog.Current.Races
            .Select(r => new A.SettingsTable(r.DefName, r.Label, existing.Contains(r.DefName))
            {
                Source = r.SourcePackageName, PackageId = r.SourcePackageId
            })
            .OrderBy(r => r.Label, StringComparer.CurrentCulture).ToArray());
        raceKey = key;
        return races;
    }

    // VF1 stores SoundDef names, not AudioIds. The directory must nevertheless be restricted
    // to the same unambiguous, in-map Core sounds that native Pawn playback will accept.
    private static bool Offer(SoundDef sound) => sound.modContentPack?.IsCoreMod == true
        && sound.context == SoundContext.MapOnly && !sound.sustain && !string.IsNullOrEmpty(sound.defName)
        && UsAudioBindings.KeyFor(sound, reportRejection: false) != null
        && SqueakSoundAvailabilityCache.Resolve(sound) is
            { State: SqueakSoundAvailabilityState.Available, Context: SqueakSoundContextKind.InMapOnly };

    private IReadOnlyList<A.SettingsOption> Sounds() => sounds ??= Array.AsReadOnly(
        DefDatabase<SoundDef>.AllDefsListForReading.Where(Offer)
            .Select(s => new A.SettingsOption(s.defName, string.IsNullOrEmpty(s.label) ? s.defName : s.label))
            .OrderBy(s => s.Label, StringComparer.CurrentCulture).ToArray());

    private static A.SettingsFallback Unavailable(string reason) => new(false, false, false,
        Array.Empty<A.FallbackAction>(), Array.Empty<A.SettingsOption>(), reason);

    private static bool Mounted(ThingDef race) => race.comps?.Any(c => c is CompProperties_Squeaker) == true;

    public A.SettingsFallback Fallback(A.SettingsTarget target)
    {
        if (target.Kind != A.SettingsKind.Pawn || target.Child != "" || string.IsNullOrEmpty(target.DefName)
            || !GameRuntime.IsOwnerThread || closed || !persistence.WindowWritable)
            return Unavailable("UnavailableTarget");
        var key = (target, Store.Current);
        if (table != null && tableKey == key) return table;
        if (Scribe.mode != LoadSaveMode.Inactive) return Unavailable("SettingsWriterBusy");
        if (DefDatabase<ThingDef>.GetNamedSilentFail(target.DefName) is not { } def || !IsRace(def))
            return Unavailable("UnavailableTarget");

        var race = new RaceKey(def.defName);
        var active = Store.For(race);
        var maintainer = Store.HasMaintainerSource(race);
        tableKey = key;
        if (!Store.TryReadPlayerTable(race, out loadedDelta, out hadFile)
            || !maintainer && hadFile != (active != null))
            return table = Unavailable("UnreadableFallbackTable");
        var rows = new List<A.FallbackAction>();
        if (active != null)
            foreach (string action in BuiltInActionKeys.All)
            {
                active.SoundKeys.TryGetValue(action, out var effective);
                string? value = null;
                loadedDelta?.Overrides.TryGetValue(action, out value);
                rows.Add(new(action, Label(action), value, effective));
            }
        string status = active != null && !Mounted(def) ? "US.VF1.Status.SavedRestart".Translate().ToString() : "";
        return table = new(active != null, maintainer, true, rows.AsReadOnly(),
            active == null ? Array.Empty<A.SettingsOption>() : Sounds(), status);
    }

    private bool StillCurrent(RaceKey race)
    {
        if (!Store.TryReadPlayerTable(race, out var current, out bool exists) || exists != hadFile) return false;
        if (current == null || loadedDelta == null) return current == loadedDelta;
        return current.Overrides.Count == loadedDelta.Overrides.Count
            && current.Overrides.All(x => loadedDelta.Overrides.TryGetValue(x.Key, out string? key) && key == x.Value);
    }

    private A.SettingsResult EditFallback(A.SettingsCommand command)
    {
        var target = command is A.SetFallback entry ? entry.Target : ((A.ChangeFallback)command).Target;
        if (Scribe.mode != LoadSaveMode.Inactive) return Rejected("SettingsWriterBusy");
        var current = Fallback(target);
        if (!current.Editable) return Rejected(current.Status);
        var race = new RaceKey(target.DefName);
        if (!StillCurrent(race))
        {
            table = null;
            return Rejected("FallbackChangedSinceRead");
        }

        Store.StoreOutcome result;
        switch (command)
        {
            case A.SetFallback change when current.Exists && BuiltInActionKeys.Contains(change.Action):
                if (!string.IsNullOrEmpty(change.Sound) &&
                    (DefDatabase<SoundDef>.GetNamedSilentFail(change.Sound) is not { } sound || !Offer(sound)))
                    return Rejected("UnavailableSound");
                var writes = loadedDelta == null ? new Dictionary<string, string>(StringComparer.Ordinal)
                    : new Dictionary<string, string>(loadedDelta.Overrides, StringComparer.Ordinal);
                writes.TryGetValue(change.Action, out var previous);
                if (previous == change.Sound) return Unchanged;
                if (change.Sound == null) writes.Remove(change.Action);
                else writes[change.Action] = change.Sound;
                result = Store.SaveProfile(race, new FallbackDelta(writes));
                break;
            case A.ChangeFallback { Operation: A.FallbackOperation.Create } when !current.Exists:
                result = Store.SaveProfile(race, new FallbackDelta(new Dictionary<string, string>()));
                break;
            case A.ChangeFallback { Operation: A.FallbackOperation.Restore } when current.Maintainer:
                result = Store.RestoreDefault(race);
                break;
            case A.ChangeFallback { Operation: A.FallbackOperation.Delete } when current.Exists && !current.Maintainer:
                result = Store.DeletePlayerTable(race);
                break;
            default: return Rejected("UnsupportedFallbackOperation");
        }
        table = null;
        if (result == Store.StoreOutcome.WrittenRuntimeNotAdopted)
            return new(A.SettingsOutcome.CommittedPending, "US.VF1.Status.SavedNotAdopted".Translate());
        if (result != Store.StoreOutcome.Written) return Rejected(result.ToString());
        bool restart = Store.For(race) != null && !Mounted(DefDatabase<ThingDef>.GetNamedSilentFail(target.DefName));
        return new(A.SettingsOutcome.Committed, restart ? "US.VF1.Status.SavedRestart".Translate().ToString() : "");
    }
}
