using System;
using System.Collections.Generic;
using System.Linq;
using UniversalSqueaker.Responses;

namespace UniversalSqueaker.Kernel;

internal enum AudioSupply { None, Unavailable, Playable }

// Fallback compares all actions in the pack pass before opening the final table.
// A direct, single-action selection and a review of an existing sound keep the full mode.
internal enum AudioPass { ByMode, PacksOnly, FinalOnly }

public sealed class AudioPackSelection
{
    public AudioDomain Domain { get; }
    public IReadOnlyList<string> Keys { get; }
    public AudioPackSelection(AudioDomain domain, IEnumerable<string> keys)
    { Domain = domain; Keys = Array.AsReadOnly(keys.ToArray()); }
}

/// <summary>One normalized audio input revision. Selected packs are a decision-time configuration filter.</summary>
public sealed class AudioCatalog
{
    public static readonly AudioCatalog Empty = new(Array.Empty<AudioCandidate>(), RootAudioIndex.Empty);
    private readonly SqueakPoolRegistry selector;
    public IReadOnlyList<VoicePackEntry> Packs { get; }
    private readonly HashSet<AudioDomain> domains;
    public bool HasDomain(AudioDomain domain) => domains.Contains(domain);

    internal AudioPass FirstPass(SelectionMode mode)
    {
        if (mode != SelectionMode.Fallback || !selector.HasFinalSource) return AudioPass.ByMode;
        return Packs.Count == 0 ? AudioPass.FinalOnly : AudioPass.PacksOnly;
    }

    internal AudioSupply Supply(SelectionContext context, SelectionMode mode, AudioPass pass, ISoundGate? gate,
        Func<AudioDomain, string, bool>? selectedPacks)
        => selector.Supply(context, mode, pass, gate, selectedPacks);

    // Review the original supply, never run selection or sample replacement audio.
    internal bool Authorizes(AudioCandidate active, SelectionContext context, SelectionMode mode,
        ISoundGate? gate, Func<AudioDomain, string, bool>? selectedPacks)
        => selector.Authorizes(active, context, mode, gate, selectedPacks);

    public AudioCatalog(IEnumerable<AudioCandidate> entries, IRootAudioSource? fallback = null,
        IEnumerable<VoicePackEntry>? nativePacks = null)
    {
        var packs = new List<VoicePackEntry>(nativePacks ?? Array.Empty<VoicePackEntry>());
        domains = new HashSet<AudioDomain>(packs.Select(x => x.Domain));
        foreach (var pack in entries.GroupBy(x => (Domain: x.SourceDomain, Pack: x.PackKey.Length == 0 ? x.EntryKey : x.PackKey)))
        {
            var actions = new Dictionary<string, IReadOnlyList<ActionSoundSet>>(StringComparer.Ordinal);
            foreach (var action in pack.Where(x => !x.IsFallback).GroupBy(x => x.Action, StringComparer.Ordinal))
                actions.Add(action.Key, Array.AsReadOnly(action.OrderBy(x => x.EntryKey, StringComparer.Ordinal)
                    .Select(x => new ActionSoundSet(x.SoundIds, x.Age, (float)x.Weight, x.Egg, x)).ToArray()));
            // Keep the old child-domain membership: even an empty regular variant can reserve
            // an exact age. A missing fallback alone is diagnostic, not a new routing domain.
            if (actions.Count != 0 || pack.Any(x => x.AudioId != "")) domains.Add(pack.Key.Domain);
            var first = pack.First();
            packs.Add(new VoicePackEntry(pack.Key.Pack, pack.Key.Domain,
                (float)(first.PackKey.Length == 0 ? first.Weight : first.PackWeight),
                pack.Where(x => x.IsFallback), actions));
        }
        Packs = Array.AsReadOnly(packs.ToArray());
        selector = new SqueakPoolRegistry(Packs, fallback ?? RootAudioIndex.Empty);
    }

    public AudioCandidate? Select(SelectionContext context, SelectionMode mode, ISoundGate gate, IRollSource rolls, Func<AudioDomain, string, bool>? selectedPacks = null)
        => Select(context, mode, AudioPass.ByMode, gate, rolls, selectedPacks);

    internal AudioCandidate? Select(SelectionContext context, SelectionMode mode, AudioPass pass,
        ISoundGate gate, IRollSource rolls, Func<AudioDomain, string, bool>? selectedPacks)
    {
        var chosen = selector.Select(context, mode, pass, gate, rolls, selectedPacks);
        if (chosen.IsNone) return null;
        var entry = chosen.SelectedVariant?.Entry;
        return new AudioCandidate(entry?.EntryKey ?? chosen.SelectedEntryKey!, chosen.SoundKey!, context.ActionKey,
            context.Domain.ResponseTarget,
            entry?.Weight ?? chosen.SelectedVariant?.Weight ?? 1, entry?.Volume ?? 1,
            context.Domain.ResponseFamily, context.Domain.ObjectNamespace ?? "", entry?.Pitch ?? 1,
            entry?.Participation, entry?.PackKey ?? chosen.PoolStableKey ?? "", entry?.PackWeight ?? 1,
            context.Domain.Xenotype?.DefName ?? "", chosen.SelectedContext!.Value.Domain, chosen.Tier);
    }
}
