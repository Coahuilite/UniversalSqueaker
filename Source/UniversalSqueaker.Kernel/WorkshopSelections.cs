using System;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace UniversalSqueaker;

internal sealed partial class KernelComposition
{
    // 0.8.0 used the active installation ID for generated keys. Only a real pair of
    // IDs from Verse can prove an alias. Never infer an owner from a missing key.
    private static bool WasAliased(ModContentPack? pack, out string owner)
    {
        owner = UsPackageIdentity.Of(pack);
        return pack != null && owner != "" && pack.PackageId != owner;
    }

    internal static void RecoverWorkshopSelections()
    {
        if (!LoadedModManager.RunningMods.Any(m => WasAliased(m, out _))) return;
        var packs = new Dictionary<string, VoicePackInfo>(StringComparer.Ordinal);
        foreach (var pack in VoicePackDirectory.Directory)
            if (WasAliased(pack.modContentPack, out _))
                packs[pack.modContentPack!.PackageId + ":" + pack.defName] = pack;

        var actions = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var def in DefDatabase<UsActionDef>.AllDefsListForReading)
        {
            if (!WasAliased(def.modContentPack, out var owner) || !ContributionAccess.Allows(def)) continue;
            string old = def.modContentPack.PackageId + "/" + def.defName;
            string key = owner + "/" + def.defName;
            // Explicit action IDs are author-owned, even when they resemble a generated ID.
            if (def.declaration.ForDef(old).Key == old && def.declaration.ForDef(key).Key == key)
                actions.Add(old, key);
        }

        foreach (var writer in locals.Values)
        {
            try { Recover(writer); }
            catch (Exception error) when (SqueakLog.IsOrdinary(error)) { DeclineSettings(writer, error); }
        }

        void Recover(GameSettingsPersistence writer)
        {
            if (!writer.WindowWritable || writer.LocalSettings.RuntimeDomain is not { } runtime) return;
            var settings = writer.LocalSettings;
            bool changed = false;
            foreach (var row in settings.voicePackSelections)
            {
                if (row == null || !row.TryDomain(out var domain)) continue;
                var keys = row.enabledPackKeys;
                for (int i = keys.Count - 1; i >= 0; i--)
                {
                    if (string.IsNullOrEmpty(keys[i]) || !packs.TryGetValue(keys[i], out var pack)
                        || HostPackSelection.Domain(pack) != domain || !pack.TryGetPackKey(out var key)
                        || !runtime.OwnsPack(key)) continue;
                    if (keys.Contains(key)) keys.RemoveAt(i);
                    else keys[i] = key;
                    changed = true;
                }
            }
            if (actions.Count != 0 && settings.actionTuning.Count != 0)
            {
                // Use the writer's exact address and preserve row order, including last-wins rows.
                var saved = settings.actionTuning.Select(SettingsJournal.ActionKey).ToHashSet();
                foreach (var row in settings.actionTuning)
                {
                    if (string.IsNullOrEmpty(row.actionKey) || !actions.TryGetValue(row.actionKey, out var key)
                        || runtime.OwnsAction(row.actionKey) || !runtime.OwnsAction(key)
                        || saved.Contains(SettingsJournal.ActionKey(row) with { Action = key })) continue;
                    row.actionKey = key;
                    changed = true;
                }
            }
            if (changed) writer.QueueStartupRepair();
        }
    }

    // Use the existing persist-before-adopt transaction. A missing, rejected or ambiguous
    // replacement leaves the original binding and its last good snapshot untouched.
    internal static void RecoverWorkshopSources(BehaviorSourceState state, BehaviorSourceDirectory directory)
    {
        if (state.Bindings.Count == 0) return;
        foreach (var def in DefDatabase<UsBehaviorSourceDef>.AllDefsListForReading)
        {
            if (!WasAliased(def.modContentPack, out var owner) || !ContributionAccess.Allows(def)) continue;
            string old = def.modContentPack.PackageId + "/" + def.defName;
            string key = owner + "/" + def.defName;
            foreach (var binding in state.Bindings.Where(b => b.SourceId == old && b.RejectedTimingXml == "").ToArray())
                if (directory.FindCaptured(binding.Domain, old) == null)
                    state.Bind(binding.Domain, key, directory);
        }
    }
}
