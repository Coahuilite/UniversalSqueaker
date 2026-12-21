using System;
using System.Collections.Generic;
using System.Linq;
using UniversalSqueaker.Kernel;
using Verse;

namespace UniversalSqueaker;

// All VF1 ownership, files and defaults belong to the independently installed product.
internal static class OfficialProfiles
{
    internal static IRootAudioHost Host { get; private set; } = null!;

    internal static void Initialize(IRootAudioHost host)
    {
        Host = host;
        var current = SqueakFallbackProfileStore.LoadOrRebuild(ReadDefinitions());
        Publish(current);
        SqueakFallbackProfileStore.RuntimePublisher = Publish;
    }

    internal static void Detach()
    {
        SqueakFallbackProfileStore.RuntimePublisher = null;
        Host = null!;
    }

    private static void Publish(BuiltInFallbackTable table)
        => Host.Publish(table.Profiles.Select(p => (p.Race.DefName, p.SoundKeys)));

    internal static bool IsRace(ThingDef def) => def.category == ThingCategory.Pawn && def.race != null
        && def.thingClass != null && typeof(Pawn).IsAssignableFrom(def.thingClass);

    internal static void FallbackProfileStoreFailed(string race, Exception error, string stage) => Host.StoreError(race, error, stage);
    internal static void FallbackAudioPublishFailed(string race, Exception error) => Host.PublishError(race, error);

    private static BuiltInFallbackTable ReadDefinitions()
    {
        List<FallbackProfile> profiles = new();
        try
        {
            foreach (UniversalSqueakerFallbackProfileDef def in DefDatabase<UniversalSqueakerFallbackProfileDef>.AllDefs)
            {
                if (def == null || string.IsNullOrWhiteSpace(def.raceDefName)) continue;
                if (def.modContentPack is not { } owner || DiscoveryRuntime.AcceptsPackage?.Invoke(UsPackageIdentity.Of(owner)) != true) continue;
                // A conditional source is dormant without a live Pawn race. Do not mount or read its copy.
                if (DefDatabase<ThingDef>.GetNamedSilentFail(def.raceDefName) is not { } race || !IsRace(race)) continue;
                if (!TryBuildProfile(def, out FallbackProfile? profile) || profile == null)
                {
                    Host.Reject(def.raceDefName, "invalid_fallback_profile");
                    continue;
                }
                profiles.Add(profile);
            }
        }
        catch (Exception ex)
        {
            Host.StoreError("*", ex, "read_sources");
            return BuiltInFallbackTable.Empty;
        }
        return profiles.Count == 0 ? BuiltInFallbackTable.Empty : new BuiltInFallbackTable(profiles);
    }

    private static bool TryBuildProfile(UniversalSqueakerFallbackProfileDef def, out FallbackProfile? profile)
    {
        profile = null;
        Dictionary<string, string> keys = new(StringComparer.Ordinal);
        foreach (UniversalSqueakerFallbackEntry entry in def.entries ?? new List<UniversalSqueakerFallbackEntry>())
        {
            if (entry == null || !BuiltInActionKeys.Contains(entry.actionKey) || string.IsNullOrWhiteSpace(entry.soundKey))
                return false;
            keys[entry.actionKey] = entry.soundKey;
        }
        if (keys.Count == 0) return false;
        profile = new FallbackProfile(new RaceKey(def.raceDefName), Math.Max(1, def.profileVersion), keys);
        return true;
    }
}
