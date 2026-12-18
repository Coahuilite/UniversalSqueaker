extern alias author;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UniversalSqueaker.Kernel;
using Result = author::UniversalSqueaker.OwnPackResult;

namespace UniversalSqueaker;

internal sealed partial class KernelComposition
{
    public Result OwnPack(Assembly caller, string defName, bool? enabled)
    {
        if (!GameRuntime.IsOwnerThread) return Result.Unavailable;
        if (ownerOf(caller) is not { } id || !hosts.ContainsKey(id)) return Result.NotAuthorized;
        if (managed) return Result.ManagedByOfficial;
        if (LocalSettingsFor(caller) is not { } writer) return Result.NotAuthorized;
        return HostPackSelection.Access(writer, id, defName, enabled);
    }
}

// The pack owner and the target owner can be different mods. Only a currently admitted
// declaration may supply a domain. Never copy foreign or stale keys from a local file.
internal static class HostPackSelection
{
    private static readonly Dictionary<string, VoicePackInfo> packsByKey = new(StringComparer.Ordinal);
    private static readonly Dictionary<(string Owner, string DefName), VoicePackInfo> packsByOwner = new();

    internal static void Index(IEnumerable<VoicePackInfo> admitted)
    {
        packsByKey.Clear();
        packsByOwner.Clear();
        foreach (var pack in admitted)
        {
            if (!pack.TryGetPackKey(out var key)) continue;
            packsByKey.TryAdd(key, pack);
            packsByOwner.TryAdd((pack.modContentPack!.PackageId.ToLowerInvariant(), pack.defName), pack);
        }
    }

    private static bool OwnedBy(VoicePackInfo pack, string id)
        => string.Equals(pack.modContentPack?.PackageId, id, StringComparison.OrdinalIgnoreCase);

    private static AudioDomain Domain(VoicePackInfo pack) => pack.scope switch
    {
        SqueakVoicePackScope.Thing or SqueakVoicePackScope.WorldObject
            => AudioDomain.NativeObject(pack.scope.ToString(), pack.targetDefName),
        // The pack directory stores an empty child on a race. Its saved row uses no xenotype.
        SqueakVoicePackScope.Race => AudioDomains.RaceOnly(pack.raceDefName),
        SqueakVoicePackScope.Xenotype => AudioDomain.LegacyRaceForm(pack.raceDefName, pack.targetDefName),
        _ => throw new ArgumentOutOfRangeException(nameof(pack.scope))
    };

    private static VoicePackSelectionRecord? Row(GameSettings settings, AudioDomain domain)
        => settings.voicePackSelections.LastOrDefault(r => r != null && r.TryDomain(out var d) && d == domain);

    private static VoicePackSelectionRecord Append(GameSettings settings, VoicePackInfo pack)
    {
        var row = new VoicePackSelectionRecord
        {
            scope = pack.scope, raceDefName = pack.raceDefName,
            xenotypeDefName = pack.scope == SqueakVoicePackScope.Xenotype ? pack.targetDefName : "",
            objectDefName = pack.scope is SqueakVoicePackScope.Thing or SqueakVoicePackScope.WorldObject
                ? pack.targetDefName : ""
        };
        settings.voicePackSelections.Add(row);
        return row;
    }

    internal static Result Access(GameSettingsPersistence writer, string id, string defName, bool? enabled)
    {
        if (string.IsNullOrEmpty(defName) || !packsByOwner.TryGetValue((id, defName), out var pack)
            || !pack.TryGetPackKey(out var key)) return Result.UnknownPack;
        var local = writer.LocalSettings;
        var domain = Domain(pack);
        var row = Row(local, domain);
        bool selected = row?.enabledPackKeys.Contains(key) == true;
        if (!enabled.HasValue || selected == enabled.Value) return selected ? Result.Enabled : Result.Disabled;

        // Normalize only this domain. Removing an empty final row must not uncover an older duplicate.
        var keys = row?.enabledPackKeys.ToList() ?? new List<string>();
        if (enabled.Value) keys.Add(key);
        else keys.RemoveAll(k => k == key);
        local.voicePackSelections.RemoveAll(r => r != null && r.TryDomain(out var d) && d == domain);
        if (keys.Count != 0) Append(local, pack).enabledPackKeys = keys;
        writer.QueueHostSelection();
        return Result.Queued;
    }

    internal static void Merge(GameSettings destination, Dictionary<AudioDomain, VoicePackSelectionRecord> output,
        string packageId, GameSettings local)
    {
        if (local.voicePackSelections.Count == 0) return;
        // Last row per domain wins within a host. Look up only its selected keys,
        // without rescanning every other host’s definitions for each row.
        var rows = new Dictionary<AudioDomain, VoicePackSelectionRecord>();
        foreach (var row in local.voicePackSelections)
            if (row != null && row.TryDomain(out var domain)) rows[domain] = row;
        foreach (var (domain, row) in rows)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var key in row.enabledPackKeys)
            {
                if (string.IsNullOrEmpty(key) || !seen.Add(key) || !packsByKey.TryGetValue(key, out var pack)
                    || !OwnedBy(pack, packageId) || Domain(pack) != domain) continue;
                if (!output.TryGetValue(domain, out var result))
                    output.Add(domain, result = Append(destination, pack));
                result.enabledPackKeys.Add(key);
            }
        }
    }
}
