#if US_RW17
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Verse;
using Verse.Sound;
using Waylith.Audio;
using AudioClip = UnityEngine.AudioClip;
using AudioSource = UnityEngine.AudioSource;
using AudioRolloffMode = UnityEngine.AudioRolloffMode;

namespace UniversalSqueaker;

/// <summary>Borrow the resources in Verse's completed selector. Never open a file or acquire a stream.</summary>
internal static class WaylithAudio
{
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "resolvedGrains")]
    internal static extern ref readonly List<ResolvedGrain> Grains(SubSoundDef subSound);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "distinctResolvedGrainsCount")]
    internal static extern ref readonly int CompletedCount(SubSoundDef subSound);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "sound")]
    private static extern ref readonly IAudioSound? Sound(AudioClip clip);

    internal static bool IsSilence(ResolvedGrain grain) => grain?.GetType() == typeof(ResolvedGrain_Silence);
    internal static bool HasClip(AudioClip? clip) => clip is not null && Sound(clip) is not null;
    internal static bool Ready(AudioClip? clip) =>
        clip is not null && Sound(clip) is { LengthFrames: > 0, Channels: > 0, Frequency: > 0 };

    // A device can disappear after catalog publication. Don't cache this in a SoundDef's availability.
    internal static bool HasOutput => AudioBackend.Current is { IsInitialized: true };
}

/// <summary>Bind the 1.7 sample layout before allowing a dispatch, not in an active audio callback.</summary>
internal sealed class WaylithSpatialOutput
{
    private readonly AccessTools.FieldRef<AudioSource, IAudioVoice?> voice = AccessTools.FieldRefAccess<AudioSource, IAudioVoice?>("_voice");
    private readonly AccessTools.FieldRef<AudioSource, float> minimum = AccessTools.FieldRefAccess<AudioSource, float>("_minDistance");
    private readonly AccessTools.FieldRef<AudioSource, float> maximum = AccessTools.FieldRefAccess<AudioSource, float>("_maxDistance");
    private readonly AccessTools.FieldRef<AudioSource, float> blend = AccessTools.FieldRefAccess<AudioSource, float>("_spatialBlend");
    private readonly AccessTools.FieldRef<AudioSource, AudioRolloffMode> rolloff = AccessTools.FieldRefAccess<AudioSource, AudioRolloffMode>("_rolloffMode");

    internal void Apply(Sample sample, FloatRange distance)
    {
        var source = sample.source;
        if (source is null) return;
        // Verse calls Sample.Update before the first voice exists. Seed both endpoints for its
        // paused start, then address only the current voice. Never retain a pooled source or voice.
        float min = distance.TrueMin, max = distance.TrueMax;
        minimum(source) = min;
        maximum(source) = max;
        if (voice(source) is not { } current) return;
        float level = blend(source);
        if (!(level > 0f)) return;
        var model = rolloff(source) == AudioRolloffMode.Linear ? AudioRolloffModel.Linear : AudioRolloffModel.Inverse;
        current.SetSpatial(true, min, max, model, Math.Clamp(level, 0f, 1f));
    }
}
#endif
