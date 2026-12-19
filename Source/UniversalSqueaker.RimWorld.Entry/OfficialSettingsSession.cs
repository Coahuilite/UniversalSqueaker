using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UniversalSqueaker.Kernel;
using Verse;
using Verse.Sound;
using Store = UniversalSqueaker.SqueakFallbackProfileStore;

namespace UniversalSqueaker;

/// <summary>One product editor over the existing runtime window session. VF1 writes never enter its journal.</summary>
internal sealed class OfficialSettingsSession(IUsRuntimeSettings runtime) : IUsSettingsSession
{
    public bool CanEdit => runtime.CanEdit && DiscoveryRuntime.Ready && UniversalSqueakerMod.Instance != null;
    public bool HasPendingEdits => runtime.HasPendingEdits;
    public SettingsSnapshot Read() => runtime.Read();
    public SettingsBehavior Behavior(SettingsTarget target) => runtime.Behavior(target);
    public SettingsAction? InspectAction(SettingsDecision decision) => runtime.InspectAction(decision);
    public SettingsInstances Instances(string query) => runtime.Instances(query);
    public IReadOnlyList<SettingsDefinition> Races() => runtime.Races();
    public string? PrepareClose(SettingsClose intent) => runtime.PrepareClose(intent);
    public SettingsCloseResult Close(SettingsClose intent) => runtime.Close(intent);
    public SettingsResult Execute(SettingsCommand command)
        => command is SetFallback or ChangeFallback
            ? CanEdit ? EditFallback(command) : Rejected("SettingsWriterBusy")
            : runtime.Execute(command);

    private static SettingsResult Rejected(string reason) => new(SettingsOutcome.Rejected, reason);
    private static readonly SettingsResult Unchanged = new(SettingsOutcome.Unchanged);
    private static string Label(string key) => ActionPresentations.IsKnown(key)
        ? ActionPresentations.Get(key).DisplayKey.Translate().ToString() : key;
    private IReadOnlyList<SettingsOption>? sounds;
    private IReadOnlyList<SettingsTable>? races;
    private (object Directory, BuiltInFallbackTable? Profiles) raceKey;
    private (SettingsTarget Target, BuiltInFallbackTable? Table) tableKey;
    private SettingsFallback? table;
    private bool hadFile;
    private FallbackDelta? loadedDelta;

    public IReadOnlyList<SettingsTable> FallbackTargets()
    {
        var key = (Races(), Store.Current);
        if (races != null && raceKey == key) return races;
        // Membership is already known. Do not open a VF1 file or bind sounds
        // for every candidate while browsing the directory.
        var existing = new HashSet<string>(Store.SupportedRaceDefNames(), StringComparer.Ordinal);
        races = Array.AsReadOnly(key.Item1
            .Select(r => new SettingsTable(r.DefName, r.Label, existing.Contains(r.DefName))
            {
                Source = r.Source, PackageId = r.PackageId
            })
            .OrderBy(r => r.Label, StringComparer.CurrentCulture).ToArray());
        raceKey = key;
        return races;
    }

    // VF1 stores SoundDef names, not AudioIds. The directory must nevertheless be restricted
    // to the same unambiguous, in-map Core sounds that native Pawn playback will accept.
    private static bool Offer(SoundDef sound) => sound.modContentPack?.IsCoreMod == true
        && sound.context == SoundContext.MapOnly && !sound.sustain && !string.IsNullOrEmpty(sound.defName)
        && OfficialProfiles.Host.CanOffer(sound);

    private IReadOnlyList<SettingsOption> Sounds() => sounds ??= Array.AsReadOnly(
        DefDatabase<SoundDef>.AllDefsListForReading.Where(Offer)
            .Select(s => new SettingsOption(s.defName, string.IsNullOrEmpty(s.label) ? s.defName : s.label))
            .OrderBy(s => s.Label, StringComparer.CurrentCulture).ToArray());

    private static SettingsFallback Unavailable(string reason) => new(false, false, false,
        Array.Empty<FallbackAction>(), Array.Empty<SettingsOption>(), reason);

    private static bool Mounted(ThingDef race) => OfficialProfiles.Host.Mounted(race);

    public SettingsFallback Fallback(SettingsTarget target)
    {
        if (target.Kind != SettingsKind.Pawn || target.Child != "" || string.IsNullOrEmpty(target.DefName)
            || !CanEdit)
            return Unavailable("UnavailableTarget");
        var key = (target, Store.Current);
        if (table != null && tableKey == key) return table;
        if (Scribe.mode != LoadSaveMode.Inactive) return Unavailable("SettingsWriterBusy");
        if (DefDatabase<ThingDef>.GetNamedSilentFail(target.DefName) is not { } def || !OfficialProfiles.IsRace(def))
            return Unavailable("UnavailableTarget");

        var race = new RaceKey(def.defName);
        var active = Store.For(race);
        var maintainer = Store.HasMaintainerSource(race);
        tableKey = key;
        if (!Store.TryReadPlayerTable(race, out loadedDelta, out hadFile)
            || !maintainer && hadFile != (active != null))
            return table = Unavailable("UnreadableFallbackTable");
        var rows = new List<FallbackAction>();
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
            active == null ? Array.Empty<SettingsOption>() : Sounds(), status);
    }

    private bool StillCurrent(RaceKey race)
    {
        if (!Store.TryReadPlayerTable(race, out var current, out bool exists) || exists != hadFile) return false;
        if (current == null || loadedDelta == null) return current == loadedDelta;
        return current.Overrides.Count == loadedDelta.Overrides.Count
            && current.Overrides.All(x => loadedDelta.Overrides.TryGetValue(x.Key, out string? key) && key == x.Value);
    }

    private SettingsResult EditFallback(SettingsCommand command)
    {
        var target = command is SetFallback entry ? entry.Target : ((ChangeFallback)command).Target;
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
            case SetFallback change when current.Exists && BuiltInActionKeys.Contains(change.Action):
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
            case ChangeFallback { Operation: FallbackOperation.Create } when !current.Exists:
                result = Store.SaveProfile(race, new FallbackDelta(new Dictionary<string, string>()));
                break;
            case ChangeFallback { Operation: FallbackOperation.Restore } when current.Maintainer:
                result = Store.RestoreDefault(race);
                break;
            case ChangeFallback { Operation: FallbackOperation.Delete } when current.Exists && !current.Maintainer:
                result = Store.DeletePlayerTable(race);
                break;
            default: return Rejected("UnsupportedFallbackOperation");
        }
        table = null;
        if (result == Store.StoreOutcome.WrittenRuntimeNotAdopted)
            return new(SettingsOutcome.CommittedPending, "US.VF1.Status.SavedNotAdopted".Translate());
        if (result != Store.StoreOutcome.Written) return Rejected(result.ToString());
        bool restart = Store.For(race) != null && !Mounted(DefDatabase<ThingDef>.GetNamedSilentFail(target.DefName));
        return new(SettingsOutcome.Committed, restart ? "US.VF1.Status.SavedRestart".Translate().ToString() : "");
    }
}
