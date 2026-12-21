using System;
using System.Collections.Generic;
using Verse;
using UniversalSqueaker.Kernel;

namespace UniversalSqueaker;

// The offline host uses the original VF1 store. The split Kernel uses RootAudioHost.
internal static partial class SqueakKernelAdapter
{
    /// <summary>
    /// Creates the immutable formal kernel source table from data Defs. US ships no seed: an absent
    /// Def database yields BuiltInFallbackTable.Empty and startup remains fully functional.
    /// </summary>
    public static BuiltInFallbackTable BuildBuiltInSource()
    {
        List<FallbackProfile> profiles = new();
        try
        {
            foreach (UniversalSqueakerFallbackProfileDef def in DefDatabase<UniversalSqueakerFallbackProfileDef>.AllDefs)
            {
                if (def == null || string.IsNullOrWhiteSpace(def.raceDefName)) continue;
                if (!TryBuildProfile(def, out FallbackProfile? profile) || profile == null)
                {
                    SqueakLog.TargetRejected(def.raceDefName, "invalid_fallback_profile");
                    continue;
                }
                profiles.Add(profile);
            }
        }
        catch (Exception ex)
        {
            SqueakLog.ResolverRebuildFailed(ex);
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

    /// <summary>Returns the store-resolved table after startup initialization, or the data source as a safe fallback.</summary>
    public static BuiltInFallbackTable BuildBuiltIn(BuiltInFallbackTable? committed = null)
    {
        var source = committed ?? SqueakFallbackProfileStore.Current ?? BuildBuiltInSource();
        var profiles = new List<FallbackProfile>();
        foreach (var profile in source.Profiles)
        {
            var keys = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var entry in profile.SoundKeys)
            {
                string? id = UsAudioBindings.KeyForName(entry.Value);
                if (id != null)
                {
                    keys.Add(entry.Key, id);
                }
            }
            profiles.Add(new FallbackProfile(profile.Race, profile.Version, keys));
        }
        return new BuiltInFallbackTable(profiles);
    }
}

public static partial class SqueakerRuntime
{
    internal static void PublishFallbackAudio(Kernel.BuiltInFallbackTable committed)
    {
        if (!UnityData.IsInMainThread) throw new InvalidOperationException("FallbackAudioOwnerThreadRequired");
        // Construct fully before replacing Audio. Existing sessions capture the new reference at their
        // next maintenance/selection; no session, opportunity, deadline, W or native comp is reset.
        var candidate = new Kernel.AudioCatalog(audioInputs.Entries, SqueakKernelAdapter.BuildBuiltIn(committed));
        Audio = candidate;
        AudioSnapshot++;
    }

    internal static void RefreshAudio()
    {
        Audio = new Kernel.AudioCatalog(audioInputs.Entries, SqueakKernelAdapter.BuildBuiltIn());
        AudioSnapshot++;
    }
}
