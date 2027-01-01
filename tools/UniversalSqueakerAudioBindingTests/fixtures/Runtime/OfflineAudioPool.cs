using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Verse.Sound;

namespace UniversalSqueaker;

// Only AdapterDoubles supplies this controllable clip state. The game uses WaylithAudio.
internal static class OfflineAudioPool
{
    internal static List<ResolvedGrain>? Grains(SubSoundDef subSound) => Pool?.GetValue(subSound) as List<ResolvedGrain>;
    internal static int CompletedCount(SubSoundDef subSound) => Completed?.GetValue(subSound) is int count ? count : 0;
    internal static bool HasClip(AudioClip? clip) => clip != null;
    internal static string? ClipFailure(AudioClip? clip) => clip == null ? "missing-clip"
        : clip.loadState == AudioDataLoadState.Loaded ? null : "clip-not-ready";
    internal static bool IsSilence(ResolvedGrain grain) => grain is ResolvedGrain_Silence;
    private static readonly FieldInfo? Pool = typeof(SubSoundDef).GetField("resolvedGrains", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo? Completed = typeof(SubSoundDef).GetField("distinctResolvedGrainsCount", BindingFlags.NonPublic | BindingFlags.Instance);
}
