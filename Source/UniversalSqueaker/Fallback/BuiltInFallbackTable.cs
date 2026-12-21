using System;
using System.Collections.Generic;

namespace UniversalSqueaker.Kernel;

/// <summary>
/// Field-presence fallback override. A listed action key is an explicit player override even when
/// its value equals the source value; omitted keys continue to inherit the source profile. An
/// EMPTY sound value is VF1's explicit delete marker: the key is present (the player touched it)
/// but resolves to no sound - "unset" and "inherit" stay different states, and the kernel stays
/// pure string data.
/// </summary>
public sealed class FallbackDelta
{
    public readonly IReadOnlyDictionary<string, string> Overrides;

    public FallbackDelta(IReadOnlyDictionary<string, string> overrides)
    {
        // Defensive copy: constructor must not retain caller-mutated dictionary references.
        if (overrides == null) throw new ArgumentNullException(nameof(overrides));
        Dictionary<string, string> copy = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> entry in overrides) copy.Add(entry.Key, entry.Value);
        Overrides = new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(copy);
        foreach (KeyValuePair<string, string> entry in copy)
        {
            if (!BuiltInActionKeys.Contains(entry.Key))
                throw new ArgumentException("Fallback delta contains a non-built-in action key: " + entry.Key, nameof(overrides));
            if (entry.Value == null)
                throw new ArgumentException("Fallback delta contains a null sound key for action: " + entry.Key, nameof(overrides));
        }
    }

    public bool IsEmpty => Overrides.Count == 0;
}

public enum CopyDisposition
{
    KeepCopy,
    RebuildFromSource,
    MergeDelta,
}

/// <summary>Pure Config-copy lifecycle decisions. File absence is normalized by the store to corrupt=true.
///
/// <para><b>VF1 finalized ruling (2026-10-07): a shipped-data version bump does NOT drop the player's
/// delta.</b> Only corruption rebuilds; any readable copy - old version included - keeps its
/// field-presence overrides, because they name what the PLAYER touched, not what the maintainer
/// shipped. The store re-stamps a version-skewed copy when it merges (or when such a copy carries
/// no delta), so the version field stays informational, never a deletion trigger.</para></summary>
public static class FallbackProfileOperations
{
    public static CopyDisposition DecideCopy(FallbackProfile source, FallbackDelta? delta, int copyVersion, bool copyCorrupt)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));
        if (copyCorrupt) return CopyDisposition.RebuildFromSource;
        return delta != null ? CopyDisposition.MergeDelta : CopyDisposition.KeepCopy;
    }

    /// <summary>True when a readable copy's version stamp lags or differs from the source - the store
    /// then re-stamps the file (content unchanged by itself) so the version field cannot silently rot.</summary>
    public static bool NeedsRestamp(FallbackProfile source, int copyVersion)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));
        return copyVersion != source.Version;
    }

    /// <summary>Returns a new profile with the source's race/version and source keys overridden per
    /// present delta key. VF1: a delta key whose value is the empty string DELETES the source entry
    /// (the explicit unset marker); any other present key overrides or adds.</summary>
    public static FallbackProfile Merge(FallbackProfile source, FallbackDelta delta)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));
        if (delta == null) throw new ArgumentNullException(nameof(delta));
        Dictionary<string, string> merged = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> entry in source.SoundKeys) merged.Add(entry.Key, entry.Value);
        foreach (KeyValuePair<string, string> entry in delta.Overrides)
        {
            if (entry.Value.Length == 0) merged.Remove(entry.Key);
            else merged[entry.Key] = entry.Value;
        }
        return new FallbackProfile(source.Race, source.Version, merged);
    }
}

/// <summary>
/// 内置 fallback 数据表条目（数据注入）。profile 的动作键始终是字符串，
/// 并由 <see cref="BuiltInActionKeys"/> 封闭校验；产品种子由适配层从数据文件注入，
/// 内核不携带任何种族种子或产品声音键。
/// </summary>
public sealed class FallbackProfile
{
    public readonly RaceKey Race;
    public readonly int Version;
    public readonly IReadOnlyDictionary<string, string> SoundKeys;

    public FallbackProfile(RaceKey race, int version, IReadOnlyDictionary<string, string> soundKeys)
    {
        Race = race;
        Version = version;
        // Defensive copy: constructor must not retain caller-mutated dictionary references.
        if (soundKeys == null) throw new ArgumentNullException(nameof(soundKeys));
        Dictionary<string, string> copy = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> entry in soundKeys) copy.Add(entry.Key, entry.Value);
        SoundKeys = new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(copy);
        foreach (KeyValuePair<string, string> entry in copy)
        {
            if (!BuiltInActionKeys.Contains(entry.Key))
                throw new ArgumentException("Fallback profile contains a non-built-in action key: " + entry.Key, nameof(soundKeys));
            if (string.IsNullOrWhiteSpace(entry.Value))
                throw new ArgumentException("Fallback profile contains an empty sound key for action: " + entry.Key, nameof(soundKeys));
        }
    }

    /// <summary>纯字符串查表：只有内置清单内的键可以命中 profile。</summary>
    public bool TryGetSoundKey(string actionKey, out string? soundKey)
    {
        soundKey = null;
        return BuiltInActionKeys.Contains(actionKey) && SoundKeys.TryGetValue(actionKey, out soundKey);
    }
}

public sealed class BuiltInFallbackTable
#if !US_OFFICIAL
    : IRootAudioSource
#endif
{
    public static readonly BuiltInFallbackTable Empty = new(Array.Empty<FallbackProfile>());

    private readonly IReadOnlyDictionary<AudioDomain, FallbackProfile> byRoot;

    public BuiltInFallbackTable(IReadOnlyList<FallbackProfile> profiles)
    {
        Dictionary<AudioDomain, FallbackProfile> map = new();
        foreach (FallbackProfile profile in profiles ?? Array.Empty<FallbackProfile>())
        {
            if (profile == null) continue;
            map[new AudioDomain(profile.Race, null)] = profile;
        }
        byRoot = map;
    }
    public IEnumerable<FallbackProfile> Profiles => byRoot.Values;

    public FallbackProfile? For(RaceKey race) => byRoot.TryGetValue(new AudioDomain(race, null), out var profile) ? profile : null;

    /// <summary>Select 内置 tier 查表：字符串 action key 经内置清单校验后映射到 profile SoundDef key。</summary>
    public bool TryGetSoundKey(RaceKey race, string actionKey, out string? soundKey)
        => TryGetRootSound(new AudioDomain(race, null), actionKey, out soundKey);

    // Only declared target roots carry final supply. An unrelated root never borrows a race key.
    public bool TryGetRootSound(AudioDomain root, string actionKey, out string? soundKey)
    {
        soundKey = null;
        return byRoot.TryGetValue(root, out var profile) && profile.TryGetSoundKey(actionKey, out soundKey);
    }
}
