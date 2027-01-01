using System;
using System.Collections.Generic;
using Verse;
using Verse.Sound;

namespace UniversalSqueaker;

/// <summary>Bind references on demand once native audio resolution has completed.</summary>
internal static class UsAudioBindings
{
    private static readonly Dictionary<string, SoundDef> objects = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, SoundDef> pending = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string?> owners = new(StringComparer.Ordinal);
    private static readonly HashSet<SoundDef> reported = new();
    private static bool ready;

    internal static void InitializeAfterNativeAudioResolution(Action initialize)
    {
        LongEventHandler.ExecuteWhenFinished(() => LongEventHandler.ExecuteWhenFinished(initialize));
    }

    internal static void Publish()
    {
        owners.Clear();
        ResetObjects();
        ready = true;
    }

    private static void ResetObjects()
    {
        objects.Clear();
        pending.Clear();
        reported.Clear();
    }

    // Only a language reload may replace a requested object. Lookup still checks
    // its original provider, including requests that never became playable.
    internal static void Rebind()
    {
        SqueakSoundAvailabilityCache.Clear();
        ResetObjects();
        foreach (string name in owners.Keys)
        {
            if (Lookup(name) is not { } next)
            {
                SqueakLog.AudioBindingRejected(name, "ReloadSourceUnavailable");
                continue;
            }
            Bind(next);
        }
    }

    private static SoundDef? Lookup(string name)
    {
        if (!ready || string.IsNullOrWhiteSpace(name) || name != name.Trim() || name.Contains("/")) return null;
        var sound = DefDatabase<SoundDef>.GetNamedSilentFail(name);
        // A later table publication must not redirect an existing pack or active sound.
        if (objects.TryGetValue(name, out var bound) && !ReferenceEquals(bound, sound)) return null;
        if (pending.TryGetValue(name, out var original) && !ReferenceEquals(original, sound)) return null;
        if (owners.TryGetValue(name, out var package) && sound?.modContentPack?.PackageId != package) return null;
        return sound?.defName == name ? sound : null;
    }

    // Browsing the official inventory checks the very same final object, without publishing
    // it as a playback binding. The table and pack publishers bind their own references.
    internal static string? KeyFor(SoundDef? sound, bool reportRejection = true)
        => sound != null && ReferenceEquals(sound, Lookup(sound.defName))
            ? AvailableKey(sound, reportRejection) : null;

    private static string? AvailableKey(SoundDef sound, bool reportRejection)
    {
        var availability = SqueakSoundAvailabilityCache.Resolve(sound);
        if (availability.State == SqueakSoundAvailabilityState.Available)
            return sound.defName;
        if (reportRejection && reported.Add(sound))
            SqueakLog.AudioBindingRejected(sound.defName, "UnsafeNativePool", availability.Diagnostic);
        return null;
    }

    internal static string? KeyForName(string name)
    {
        if (Lookup(name) is not { } sound) return null;
        owners.TryAdd(name, sound.modContentPack?.PackageId);
        return Bind(sound);
    }

    private static string? Bind(SoundDef sound)
    {
        string name = sound.defName;
        if (AvailableKey(sound, reportRejection: true) == null)
        {
            objects.Remove(name);
            pending[name] = sound;
            return null;
        }
        pending.Remove(name);
        objects[name] = sound;
        return name;
    }

    // Only at main-thread lifecycle boundaries. Never scan the database or retry in playback.
    internal static bool RetryPending()
    {
        if (pending.Count == 0) return false;
        bool changed = false;
        foreach (var name in new List<string>(pending.Keys))
        {
            if (Lookup(name) is not { } sound) continue;
            SqueakSoundAvailabilityCache.ForgetRejection(sound);
            if (Bind(sound) != null) changed = true;
        }
        return changed;
    }

    internal static SoundDef? Resolve(string key)
        => key != null && objects.TryGetValue(key, out var sound) ? sound : null;
}
