using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace UniversalSqueaker.UI;

// One window borrows the game's textures. Neither missing artwork nor a faction
// association changes which definitions are listed or which domains exist.
internal sealed class PawnIcons
{
    private readonly Dictionary<(bool Xenotype, string Name), Texture2D> cache = new();
    private ILookup<ThingDef, FactionDef>? factions;

    internal Texture2D Get(SettingsTarget target) => target.Child.Length == 0
        ? Get(target.DefName, false) : Get(target.Child, true);

    internal Texture2D Get(string name, bool xenotype)
    {
        if (cache.TryGetValue((xenotype, name), out var icon)) return icon;
        var texture = xenotype ? Xenotype(name) : Race(name);
        return cache[(xenotype, name)] = Usable(texture) ? texture! : TexButton.ShowColonistBar;
    }

    private static bool Usable(Texture2D? texture) => texture != null && texture != BaseContent.BadTex;

    private static Texture2D? Xenotype(string name)
    {
        if (!ModsConfig.BiotechActive) return null;
        // Use the same path as XenotypeDef.Icon, without logging a missing optional asset.
        string? path = DefDatabase<XenotypeDef>.GetNamedSilentFail(name)?.iconPath;
        return string.IsNullOrEmpty(path) ? null : ContentFinder<Texture2D>.Get(path, false);
    }

    private Texture2D? Race(string name)
    {
        var race = DefDatabase<ThingDef>.GetNamedSilentFail(name);
        if (race?.modContentPack is not { } pack) return null;
        if (ModsConfig.BiotechActive && ReferenceEquals(race, ThingDefOf.Human) &&
            XenotypeDefOf.Baseliner is { } baseline)
        {
            var portrait = Xenotype(baseline.defName);
            if (Usable(portrait)) return portrait;
        }

        // Match the actual basic member, not a name prefix or just a shared package.
        // Prefer the playable faction when several factions represent the same race.
        factions ??= DefDatabase<FactionDef>.AllDefs
            .Where(f => f.basicMemberKind?.race != null && f.modContentPack == f.basicMemberKind.race.modContentPack)
            .OrderByDescending(f => f.isPlayer).ThenBy(f => f.hidden)
            .ThenBy(f => f.defName, StringComparer.Ordinal)
            .ToLookup(f => f.basicMemberKind.race);

        // The global finder would also resolve the generic settlement supplied by
        // Core. Only use artwork the race pack itself supplies for these paths.
        var textures = pack.GetContentHolder<Texture2D>();
        Texture2D? settlement = null;
        foreach (var faction in factions[race])
        {
            if (!string.IsNullOrEmpty(faction.factionIconPath))
            {
                var badge = textures.Get(faction.factionIconPath);
                if (Usable(badge)) return badge;
            }
            if (!Usable(settlement) && !string.IsNullOrEmpty(faction.settlementTexturePath))
                settlement = textures.Get(faction.settlementTexturePath);
        }
        if (Usable(settlement)) return settlement;
        return string.IsNullOrEmpty(race.uiIconPath) ? null : race.uiIcon;
    }
}
