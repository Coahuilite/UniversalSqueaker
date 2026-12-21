using System.Collections.Generic;

namespace UniversalSqueaker.Kernel;

/// <summary>Optional last supply for an exact root. No store, product or game types.</summary>
public interface IRootAudioSource
{
    bool TryGetRootSound(AudioDomain root, string actionKey, out string? soundKey);
}

internal sealed class RootAudioIndex : IRootAudioSource
{
    internal static readonly RootAudioIndex Empty = new(new Dictionary<(AudioDomain, string), string>());
    private readonly Dictionary<(AudioDomain, string), string> sounds;
    internal bool IsEmpty => sounds.Count == 0;

    internal RootAudioIndex(Dictionary<(AudioDomain, string), string> sounds)
        => this.sounds = sounds;

    public bool TryGetRootSound(AudioDomain root, string actionKey, out string? soundKey)
        => sounds.TryGetValue((root, actionKey), out soundKey);
}
