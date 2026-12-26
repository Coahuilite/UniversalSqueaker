using System;
using System.Collections.Generic;
using UniversalSqueaker.Kernel;

namespace UniversalSqueaker;

internal static class HostPackSelection
{
    private static readonly Dictionary<string, VoicePackInfo> packsByKey = new(StringComparer.Ordinal);

    internal static void Index(IEnumerable<VoicePackInfo> admitted)
    {
        packsByKey.Clear();
        foreach (var pack in admitted)
        {
            if (!pack.TryGetPackKey(out var key)) continue;
            packsByKey.TryAdd(key, pack);
        }
    }

    internal static bool Matches(ProductCatalog runtime, AudioDomain domain, string key)
        => !string.IsNullOrEmpty(key) && runtime.OwnsPack(key)
            && packsByKey.TryGetValue(key, out var pack) && Domain(pack) == domain;

    // Retain missing selections for recovery without advertising another active product's packs.
    internal static bool Visible(ProductCatalog runtime, string key)
        => !string.IsNullOrEmpty(key) && (runtime.OwnsPack(key) || !runtime.UnavailablePack(key));

    internal static AudioDomain Domain(VoicePackInfo pack) => pack.scope switch
    {
        SqueakVoicePackScope.Thing or SqueakVoicePackScope.WorldObject
            => AudioDomain.NativeObject(pack.scope.ToString(), pack.targetDefName),
        // The pack directory stores an empty child on a race. Its saved row uses no xenotype.
        SqueakVoicePackScope.Race => AudioDomains.RaceOnly(pack.raceDefName),
        SqueakVoicePackScope.Xenotype => AudioDomain.LegacyRaceForm(pack.raceDefName, pack.targetDefName),
        _ => throw new ArgumentOutOfRangeException(nameof(pack.scope))
    };
}
