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

    internal static IReadOnlyList<ResolvedGrain>? Read(SubSoundDef? subSound)
    {
        if (subSound == null || NativePool.Grains(subSound) is not { Count: > 0 } grains) return null;
        int count = NativePool.CompletedCount(subSound);
        if (count <= 0 || grains.Distinct().Count() != count) return null;
        foreach (var grain in grains)
        {
            if (grain is ResolvedGrain_Clip clip ? !NativePool.Ready(clip.clip) : !NativePool.IsSilence(grain))
                return null;
        }
        return grains;
    }
}
