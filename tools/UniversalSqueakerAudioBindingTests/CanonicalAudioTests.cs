using System;
using System.Collections.Generic;
using System.Linq;
using UniversalSqueaker;
using UniversalSqueaker.Authoring;
using UniversalSqueaker.Kernel;
using Verse;

internal static partial class Program
{
    private static List<VoicePackEntry> ProjectSelection(SqueakXenotypeCatalogSnapshot directory, Dictionary<AudioDomain, HashSet<string>> selection)
    {
        SqueakerMod.Settings.voicePackSelections = selection.Select(x => new VoicePackSelectionRecord
        {
            scope = x.Key.Xenotype.HasValue ? SqueakVoicePackScope.Xenotype : SqueakVoicePackScope.Race,
            raceDefName = x.Key.Race.DefName, xenotypeDefName = x.Key.Xenotype?.DefName ?? "", enabledPackKeys = x.Value.ToList()
        }).ToList();
        SqueakerMod.Settings.PublishBehaviorConfiguration();
        return SqueakerRuntime.Audio.Packs.Where(x => selection.TryGetValue(x.Domain, out var keys) && keys.Contains(x.PackKey)).ToList();
    }

    private static void CallerConsumption()
    {
        var domain = AudioDomains.RaceOnly("Ratkin");
        var definitions = new DefinitionCatalog(0, 0, true);
        var builder = new AudioInputBuilder(definitions);
        var pack = new VoicePackDeclaration { Subject = "Ratkin" };
        pack.Entries.Add(new VoiceEntry { Key = "all", Action = CoreActions.Work, Sound = "Ratkin1" });
        pack.Entries.Add(new VoiceEntry { Key = "child", Action = CoreActions.Work, Sound = "Unsafe", Age = AgeBucket.Child });
        Check(builder.AddPack("entry.author", "Pack", pack, new("Pawn", "", "Ratkin"), UsAudioBindings.KeyForName), "canonical caller validates author audio directly");
        var audio = new AudioCatalog(builder.Entries);
        var context = new SelectionContext(domain, CoreActions.Work, AgeBucket.Adult, true);
        var chosen = audio.Select(context, SqueakKernelAdapter.GateFor(null, null, null), new NoRolls());
        Check(chosen?.AudioId == "Ratkin1" && chosen.PackKey == "entry.author:Pack", "normal caller keeps pack attribution separate from the sound name");
        Check(ReferenceEquals(UsAudioBindings.Resolve(chosen!.AudioId), DefDatabase<SoundDef>.GetNamedSilentFail("Ratkin1")), "normal caller consumes identical validated final SoundDef");
        Check(chosen.EntryKey == "entry.author/Pack/all" && chosen.SourceDomain == domain, "canonical entry/context survive without metadata reverse mapping or reroll");
        Check(audio.Select(new SelectionContext(domain, CoreActions.Work, AgeBucket.Child, true),
            SqueakKernelAdapter.GateFor(null, null, null), new NoRolls()) == null, "rejected exact-age declaration never unlocks all-age");
        var order = new VoicePackDeclaration { Subject = "Ratkin" };
        order.Entries.Add(new VoiceEntry { Key = "order", Action = CoreActions.Call, Sounds = new List<string> { "Z_Audio", "A_Audio" } });
        Check(builder.AddPack("order", "Pack", order, new("Pawn", "", "Ratkin"), UsAudioBindings.KeyForName), "multi-sound declaration uses same canonical input");
        var expanded = new AudioCatalog(builder.Entries);
        Check(expanded.Packs.Single(x => x.PackKey == "order:Pack").Actions[CoreActions.Call][0].SoundKeys.SequenceEqual(new[] { "A_Audio", "Z_Audio" }), "sound names retain ordinal order independent of their providers");
        int reads = SqueakSoundAvailabilityCache.ResolveCalls;
        var selected = new HashSet<string>(StringComparer.Ordinal);
        bool Filter(AudioDomain exact, string key) => exact == domain && selected.Contains(key);
        Check(audio.Select(context, SqueakKernelAdapter.GateFor(null, null, null), new NoRolls(), Filter) == null, "disabled pack filters the same catalog");
        selected.Add("entry.author:Pack");
        Check(audio.Select(context, SqueakKernelAdapter.GateFor(null, null, null), new NoRolls(), Filter) != null
            && SqueakSoundAvailabilityCache.ResolveCalls == reads, "reenable uses same catalog without native pool rebuild");
        Check(UsAudioBindings.Resolve("actual.provider/Ratkin1") == null, "normal caller has no provider-prefixed alias");
#if US_LEGACY_PLAYBACK
        // The original VF1 host and these assertions replay together at 68dbd5c.
        var source = new BuiltInFallbackTable(new[] { new FallbackProfile(domain.Race, 1, new Dictionary<string, string> { [CoreActions.Work] = "Ratkin1" }) });
        SqueakFallbackProfileStore.Current = source;
        Check(SqueakKernelAdapter.BuildBuiltIn().For(domain.Race)!.SoundKeys[CoreActions.Work] == "Ratkin1"
            && ReferenceEquals(UsAudioBindings.Resolve("Ratkin1"), DefDatabase<SoundDef>.GetNamedSilentFail("Ratkin1")),
            "final fallback binds the same native sound as the pack");
        Check(source.For(domain.Race)!.SoundKeys[CoreActions.Work] == "Ratkin1", "normalization does not mutate persisted resource references");
#endif
    }
}
