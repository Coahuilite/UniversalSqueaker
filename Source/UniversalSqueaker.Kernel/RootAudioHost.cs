extern alias author;
using System;
using System.Collections.Generic;
using System.Linq;
using UniversalSqueaker.Kernel;
using Verse;
using Verse.Sound;

namespace UniversalSqueaker;

internal sealed class RootAudioHost : author::UniversalSqueaker.IRootAudioHost
{
    internal static IReadOnlyList<string> Races { get; private set; } = Array.Empty<string>();
    internal static IRootAudioSource Source { get; private set; } = RootAudioIndex.Empty;

    public void Publish(IEnumerable<(string Race, IReadOnlyDictionary<string, string> Sounds)> roots)
    {
        if (!GameRuntime.IsOwnerThread || !KernelComposition.ProvidesManagement)
            throw new InvalidOperationException("RootSourceNotAuthorized");

        var races = new List<string>();
        var sounds = new Dictionary<(AudioDomain, string), string>();
        foreach (var (race, entries) in roots)
        {
            if (DefDatabase<ThingDef>.GetNamedSilentFail(race)?.race == null) continue;
            var domain = new AudioDomain(new RaceKey(race), null);
            races.Add(race);
            foreach (var (action, reference) in entries)
                if (UsAudioBindings.KeyForName(reference) is { } key) sounds.Add((domain, action), key);
        }

        // Publish the prepared revision before committing its derived membership.
        var membership = races.AsReadOnly();
        var index = new RootAudioIndex(sounds);
        SqueakerRuntime.PublishRootAudio(index);
        Source = index;
        Races = membership;
    }

    public bool CanOffer(SoundDef sound) => UsAudioBindings.KeyFor(sound, reportRejection: false) != null
        && SqueakSoundAvailabilityCache.Resolve(sound) is
            { State: SqueakSoundAvailabilityState.Available, Context: SqueakSoundContextKind.InMapOnly };
    public bool Mounted(ThingDef race) => race.comps?.Any(c => c is CompProperties_Squeaker) == true;
    public void StoreError(string target, Exception error, string stage) => SqueakLog.FallbackProfileStoreFailed(target, error, stage);
    public void PublishError(string target, Exception error) => SqueakLog.FallbackAudioPublishFailed(target, error);
    public void Reject(string target, string reason) => SqueakLog.TargetRejected(target, reason);
}
