using System;
using System.Collections.Generic;
using Verse;
using Verse.Sound;

namespace UniversalSqueaker;

/// <summary>Bind references on demand once native audio resolution has completed.</summary>
internal static class UsAudioBindings
{
    private static readonly Dictionary<string, SoundDef> objects = new(StringComparer.Ordinal);
    private static readonly HashSet<SoundDef> reported = new();
    private static bool ready;

    internal static void InitializeAfterNativeAudioResolution(Action initialize)
    {
        LongEventHandler.ExecuteWhenFinished(() => LongEventHandler.ExecuteWhenFinished(initialize));
    }

    internal static void Publish()
    {
        objects.Clear();
        reported.Clear();
        ready = true;
    }

#if US_SPLIT_KERNEL
    private static Dictionary<string, string?>? owners;

    // A language switch disposes the old clips. Resolve only previously
    // admitted keys, retaining the supplying package and native availability gate.
    internal static void Rebind()
    {
        if (owners == null)
        {
            owners = new(StringComparer.Ordinal);
            foreach (var (name, sound) in objects) owners.Add(name, sound.modContentPack?.PackageId);
        }
        SqueakSoundAvailabilityCache.Clear();
        Publish();
        foreach (var (name, package) in owners)
        {
            if (Lookup(name) is not { } next || next.modContentPack?.PackageId != package)
            {
                SqueakLog.AudioBindingRejected(name, "ReloadSourceUnavailable");
                continue;
            }
            if (AvailableKey(next, reportRejection: true) != null) objects.Add(name, next);
        }
    }
#endif

    private static SoundDef? Lookup(string name)
    {
        if (!ready || string.IsNullOrWhiteSpace(name) || name != name.Trim() || name.Contains("/")) return null;
        var sound = DefDatabase<SoundDef>.GetNamedSilentFail(name);
        // A later table publication must not redirect an existing pack or active sound.
        if (objects.TryGetValue(name, out var bound) && !ReferenceEquals(bound, sound)) return null;
        return sound?.defName == name ? sound : null;
    }

    // Browsing the official inventory checks the very same final object, without publishing
    // it as a playback binding. The table and pack publishers bind their own references.
    internal static string? KeyFor(SoundDef? sound, bool reportRejection = true)
        => sound != null && ReferenceEquals(sound, Lookup(sound.defName))
            ? AvailableKey(sound, reportRejection) : null;

    private static string? AvailableKey(SoundDef sound, bool reportRejection)
    {
        if (SqueakSoundAvailabilityCache.Resolve(sound).State == SqueakSoundAvailabilityState.Available)
            return sound.defName;
        if (reportRejection && reported.Add(sound))
            SqueakLog.AudioBindingRejected(sound.defName, "UnsafeNativePool");
        return null;
    }

    internal static string? KeyForName(string name)
    {
        if (Lookup(name) is not { } sound || AvailableKey(sound, reportRejection: true) == null) return null;
        objects[name] = sound;
        return name;
    }

    internal static SoundDef? Resolve(string key)
        => key != null && objects.TryGetValue(key, out var sound) ? sound : null;
}
