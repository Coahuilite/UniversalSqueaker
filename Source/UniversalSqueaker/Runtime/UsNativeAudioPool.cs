using System.Collections.Generic;
using System.Linq;
#if US_SPLIT_KERNEL
using NativePool = UniversalSqueaker.WaylithAudio;
#else
using NativePool = UniversalSqueaker.OfflineAudioPool;
#endif
using UnityEngine;
using Verse.Sound;

namespace UniversalSqueaker;

/// <summary>Reads the pool the native selector actually uses; never resolves or repairs grains.</summary>
internal static class UsNativeAudioPool
{
    internal static bool HasClip(AudioClip? clip) => NativePool.HasClip(clip);

    internal static IReadOnlyList<ResolvedGrain>? Read(SubSoundDef? subSound) => Read(subSound, out _);

    internal static IReadOnlyList<ResolvedGrain>? Read(SubSoundDef? subSound, out string failure)
    {
        if (subSound == null) { failure = "missing-sub-sound"; return null; }
        if (NativePool.Grains(subSound) is not { Count: > 0 } grains) { failure = "empty-pool"; return null; }
        int count = NativePool.CompletedCount(subSound);
        if (count <= 0) { failure = "pool-not-completed"; return null; }
        int distinct = grains.Distinct().Count();
        if (distinct != count) { failure = $"count-mismatch-{count}-{distinct}"; return null; }
        for (int i = 0; i < grains.Count; i++)
        {
            if (grains[i] is ResolvedGrain_Clip clip)
            {
                if (NativePool.ClipFailure(clip.clip) is { } reason) { failure = $"grain-{i}-{reason}"; return null; }
            }
            else if (!NativePool.IsSilence(grains[i])) { failure = $"unsupported-grain-{i}"; return null; }
        }
        failure = "";
        return grains;
    }
}
