using System;
using System.Collections.Generic;
using System.Linq;
using UniversalSqueaker;
using UniversalSqueaker.Kernel;

namespace UniversalSqueaker.KernelTests;

/// <summary>验证门单测。每断言独立输出；失败计数由 Program 汇总。</summary>
public static partial class UnitTests
{
    public static void RunAll(ref int failures)
    {
        DomainKeys(ref failures);
        ActionKeyMapping(ref failures);
        VerseEventBindingContract(ref failures);
        ActionSync(ref failures);
        PoolOrdering(ref failures);
        DirectLifeStageContract(ref failures);
        SelectPackChain(ref failures);
        RemixEmptyTierRegression.RunAll(ref failures);
        DistributionBounds(ref failures);
        Determinism(ref failures);
        SoundLevelFilter(ref failures);
        EntryLevelFilter(ref failures);
        DomainStatus(ref failures);
        ModulationRules(ref failures);
        AgeDefault(ref failures);
        AgePriority(ref failures);
        VariantWeightMixing(ref failures);
        EggFiltering(ref failures);
        PackWeight(ref failures);
        SelectInvalidGuards(ref failures);
        TimingModelRules(ref failures);
        EatOccurrenceRules(ref failures);
        TriggerInvocationRules(ref failures);
        PerRacePoolIsolation(ref failures);
        EqualRouting(ref failures);
        LayeredTuning(ref failures);
        XenoDoubleKeyDomains(ref failures);
    }

    private static void Check(bool condition, string name, ref int failures)
    {
        if (condition) Console.WriteLine("  ok: " + name);
        else { Console.Error.WriteLine("  FAIL: " + name); failures++; }
    }



    private static void DomainKeys(ref int failures)
    {
        RaceKey a = new("US_Race_A");
        RaceKey b = new("US_Race_A");
        RaceKey c = new("us_race_a"); // Ordinal 区分大小写
        Check(a == b && a.GetHashCode() == b.GetHashCode(), "RaceKey value equality", ref failures);
        Check(a != c, "RaceKey case-sensitive", ref failures);
        Check(new AudioDomain(a, null) == new AudioDomain(b, null), "AudioDomain race-only equality", ref failures);
        Check(new AudioDomain(a, new XenotypeKey("US_Xeno_A")) == new AudioDomain(a, new XenotypeKey("US_Xeno_A")), "AudioDomain xenotype equality", ref failures);
        Check(new AudioDomain(a, null) != new AudioDomain(a, new XenotypeKey("US_Xeno_A")), "AudioDomain null-vs-xeno distinct", ref failures);
        Check(new AudioDomain(a, null).ToString() == "US_Race_A", "AudioDomain ToString race", ref failures);
        Check(new AudioDomain(a, new XenotypeKey("US_Xeno_A")).ToString() == "US_Race_A+US_Xeno_A", "AudioDomain ToString xeno", ref failures);

        Check(!AudioDomains.TryCreate("   ", "X", out _) && !AudioDomains.TryCreate("", "X", out _),
            "AudioDomains.TryCreate rejects whitespace/empty race", ref failures);
        Check(!AudioDomains.TryCreate("Ratkin", "   ", out _),
            "AudioDomains.TryCreate rejects whitespace-only xeno", ref failures);
        Check(AudioDomains.TryCreate("Ratkin", "", out AudioDomain emptyXeno) && emptyXeno.IsRaceOnly,
            "AudioDomains.TryCreate keeps empty xeno as race-only", ref failures);
        bool raceOnlyRejected = false;
        try
        {
            _ = AudioDomains.RaceOnly("   ");
        }
        catch (ArgumentException)
        {
            raceOnlyRejected = true;
        }
        Check(raceOnlyRejected, "AudioDomains.RaceOnly rejects whitespace-only race", ref failures);
    }





    private static void ActionSync(ref int failures)
    {
        string[] enumNames = CoreActions.All.ToArray();
        bool namesMatch = enumNames.Length == BuiltInActionKeys.All.Count && enumNames.Length == ActionKeyMirror.Count;
        for (int i = 0; i < enumNames.Length && namesMatch; i++)
            namesMatch = enumNames[i] == BuiltInActionKeys.All[i] && enumNames[i] == ActionKeyMirror.All[i];
        Check(namesMatch, "three-way sync: complete IDs == closed official membership == fixture mirror (15)", ref failures);

        Check(ActionKeyMirror.Count == 15, "three-way sync: fifteen official actions", ref failures);
    }

    private static void DirectLifeStageContract(ref int failures)
    {
        // The adapter maps RimWorld's DevelopmentalStage directly; this pure mirror locks the
        // Contract decision without linking Verse into the kernel characterization project.
        Check(DirectLifeStageBucket("Newborn") == AgeBucket.Baby && DirectLifeStageBucket("Baby") == AgeBucket.Baby,
            "life-stage Newborn/Baby map to Baby", ref failures);
        Check(DirectLifeStageBucket("Child") == AgeBucket.Child,
            "life-stage Child maps to Child", ref failures);
        Check(DirectLifeStageBucket("Adult") == AgeBucket.Adult && DirectLifeStageBucket("None") == AgeBucket.Adult,
            "life-stage Adult and other states map to Adult", ref failures);
    }

    private static AgeBucket DirectLifeStageBucket(string stage) => stage == "Newborn" || stage == "Baby"
        ? AgeBucket.Baby : stage == "Child" ? AgeBucket.Child : AgeBucket.Adult;

    private static void PoolOrdering(ref int failures)
    {
        SqueakPoolRegistry registry = Scenarios.BuildRegistry("S3-builtin-plus-xeno");
        DomainPool? race = registry.PoolFor(Scenarios.RaceDomain);
        Check(race != null && race.Entries.Count == 1, "S3 race pool 1 entry", ref failures);
        DomainPool? xeno = registry.PoolFor(Scenarios.XenoDomain);
        Check(xeno != null && xeno.Entries.Count == 1, "S3 xeno pool 1 entry", ref failures);
        Check(registry.PoolFor(new AudioDomain(new RaceKey("US_Race_Unknown"), null)) == null, "unknown race no pool", ref failures);
        // 排序：构造倒序，池应序数排序
        SqueakPoolRegistry mixed = new(new[]
        {
            ScenariosEntry("zzz.test:US_Z", Scenarios.RaceDomain),
            ScenariosEntry("aaa.test:US_A", Scenarios.RaceDomain),
        });
        DomainPool? pool = mixed.PoolFor(Scenarios.RaceDomain);
        Check(pool != null && pool.Entries[0].PackKey == "aaa.test:US_A" && pool.Entries[1].PackKey == "zzz.test:US_Z", "pool sorted by PackKey ordinal", ref failures);
    }

    private static void SelectPackChain(ref int failures)
    {
        // S2 Race 域：x 跳过（无 xeno）→ r 命中 RacePack。
        SqueakPoolRegistry s2 = Scenarios.BuildRegistry("S2-builtin-seed");
        ChainResult r = s2.Select(Ctx(Scenarios.RaceDomain, CoreActions.Call), SimGate.All, new LcgRandom(1));
        Check(r.Tier == ChainTier.RacePack && r.PoolStableKey == Scenarios.RacePackA && r.SoundKey != null && r.SoundKey.StartsWith(Scenarios.RacePackA + "_Call_"),
            "S2 race tier wins", ref failures);

        // S3 Xeno 域：x 命中 XenotypePack（1 entry 池）。
        SqueakPoolRegistry s3 = Scenarios.BuildRegistry("S3-builtin-plus-xeno");
        ChainResult x = s3.Select(Ctx(Scenarios.XenoDomain, CoreActions.Eat), SimGate.All, new LcgRandom(2));
        Check(x.Tier == ChainTier.XenotypePack && x.PoolStableKey == Scenarios.XenoPack, "S3 xeno tier wins", ref failures);

        // S4 orphan xeno 域：无池 → x None → r 命中 RacePack（orphan 保留 = 域选择存在但无包 → 回退）。
        SqueakPoolRegistry s4 = Scenarios.BuildRegistry("S4-orphan-xeno");
        ChainResult s4r = s4.Select(Ctx(Scenarios.XenoDomain, CoreActions.Sleep), SimGate.All, new LcgRandom(3));
        Check(s4r.Tier == ChainTier.RacePack, "S4 orphan xeno falls to race", ref failures);

        // S1 空池保持静默。
        SqueakPoolRegistry s1 = Scenarios.BuildRegistry("S1-empty");
        ChainResult s1r = s1.Select(Ctx(Scenarios.RaceDomain, CoreActions.Call), SimGate.All, new LcgRandom(4));
        Check(s1r.IsNone, "S1 empty pool stays silent", ref failures);

        // 精确异种包被 gate 拒绝，种族池为空。
        SqueakPoolRegistry muted = new(new[]
        {
            MutedEntry(Scenarios.XenoPack, Scenarios.XenoDomain),
        });
        ChainResult m = muted.Select(Ctx(Scenarios.XenoDomain, CoreActions.Call), SimGate.Partial, new LcgRandom(5));
        Check(m.IsNone, "muted xeno with no race audio stays silent", ref failures);
    }

    private static void DistributionBounds(ref int failures)
    {
        // entry 级：S2 Race 池 1 entry × 2 sounds → sound 级等权（400 次，界 0.3-0.7）。
        SqueakPoolRegistry s2 = Scenarios.BuildRegistry("S2-builtin-seed");
        int sound0 = 0, sound1 = 0;
        for (int seed = 1; seed <= 400; seed++)
        {
            ChainResult result = s2.Select(Ctx(Scenarios.RaceDomain, CoreActions.Call), SimGate.All, new LcgRandom(seed));
            if (result.SoundKey == null) { Check(false, "S2 always sound", ref failures); return; }
            if (result.SoundKey.EndsWith("_0")) sound0++;
            else sound1++;
        }
        double ratio = sound0 / 400.0;
        Check(ratio > 0.3 && ratio < 0.7, "S2 sound-level uniform (0.3-0.7): " + ratio.ToString("0.000"), ref failures);

        // entry 级：两 entry 池（各有 1 sound）→ 每 entry ~50%。
        SqueakPoolRegistry mixed = new(new[]
        {
            ScenariosEntry("aaa.test:US_A", Scenarios.RaceDomain, sounds: 1),
            ScenariosEntry("zzz.test:US_Z", Scenarios.RaceDomain, sounds: 1),
        });
        int a = 0, z = 0;
        for (int seed = 1; seed <= 400; seed++)
        {
            ChainResult result = mixed.Select(Ctx(Scenarios.RaceDomain, CoreActions.Call), SimGate.All, new LcgRandom(seed));
            if (result.PoolStableKey == "aaa.test:US_A") a++;
            else z++;
        }
        double ar = a / 400.0;
        Check(ar > 0.3 && ar < 0.7, "two-entry pool uniform (0.3-0.7): " + ar.ToString("0.000"), ref failures);
    }

    private static void Determinism(ref int failures)
    {
        foreach (string scenario in Scenarios.ScenarioNames)
        {
            SqueakPoolRegistry registry = Scenarios.BuildRegistry(scenario);
            foreach (AudioDomain domain in Scenarios.DomainsFor(scenario))
            {
                ChainResult first = registry.Select(Ctx(domain, CoreActions.Call), SimGate.All, new LcgRandom(42));
                ChainResult second = registry.Select(Ctx(domain, CoreActions.Call), SimGate.All, new LcgRandom(42));
                if (!(first.SoundKey == second.SoundKey && first.Tier == second.Tier && first.PoolStableKey == second.PoolStableKey))
                {
                    Check(false, "determinism " + scenario + " " + domain, ref failures);
                    return;
                }
            }
        }
        Check(true, "same seed same result across scenarios/domains", ref failures);
    }

    private static void SoundLevelFilter(ref int failures)
    {
        // S3 Xeno 池 entry：2 sounds 其中 1 个 _Muted → Partial gate 下 sound 抽取永远命中 playable 子集（1 个）。
        SqueakPoolRegistry s3 = Scenarios.BuildRegistry("S3-builtin-plus-xeno");
        for (int seed = 1; seed <= 50; seed++)
        {
            ChainResult result = s3.Select(Ctx(Scenarios.XenoDomain, CoreActions.Call), SimGate.Partial, new LcgRandom(seed));
            if (result.Tier != ChainTier.XenotypePack) { Check(false, "partial gate xeno tier", ref failures); return; }
            if (result.SoundKey == null || result.SoundKey.EndsWith("_Muted")) { Check(false, "muted sound never drawn: " + result.SoundKey, ref failures); return; }
        }
        Check(true, "sound-level filter excludes muted under Partial gate", ref failures);
    }

    private static void EntryLevelFilter(ref int failures)
    {
        // 全 Muted 的 entry 不参与 valid（entry 级过滤）→ 另一 entry 命中。
        SqueakPoolRegistry registry = new(new[]
        {
            MutedEntry("aaa.test:US_A", Scenarios.RaceDomain),
            ScenariosEntry("zzz.test:US_Z", Scenarios.RaceDomain, sounds: 1),
        });
        for (int seed = 1; seed <= 50; seed++)
        {
            ChainResult result = registry.Select(Ctx(Scenarios.RaceDomain, CoreActions.Call), SimGate.Partial, new LcgRandom(seed));
            if (result.PoolStableKey != "zzz.test:US_Z") { Check(false, "muted entry skipped: " + result.PoolStableKey, ref failures); return; }
        }
        Check(true, "entry-level filter skips fully-muted entries", ref failures);
    }

    private static void DomainStatus(ref int failures)
    {
        Check(AudioDomainStatuses.Classify(new AudioDomain(Scenarios.RaceA, null), true, true, true) == AudioDomainStatus.Available, "status available", ref failures);
        Check(AudioDomainStatuses.Classify(new AudioDomain(Scenarios.RaceA, null), true, false, true) == AudioDomainStatus.Orphan, "status orphan (assembled, no selection)", ref failures);
        Check(AudioDomainStatuses.Classify(new AudioDomain(Scenarios.RaceA, new XenotypeKey("US_Xeno_A")), false, true, true) == AudioDomainStatus.TargetUnavailable, "status target unavailable", ref failures);
        Check(AudioDomainStatuses.Classify(new AudioDomain(Scenarios.RaceA, new XenotypeKey("US_Xeno_A")), false, true, false) == AudioDomainStatus.Dormant, "status dormant (biotech off)", ref failures);
    }

    private static void ModulationRules(ref int failures)
    {
        ModulationAxis mood = new(true, 0.8f, false, 1f, false, (1f, 1f));
        ModulationAxis age = new(false, 1f, true, 1.2f, true, (0.9f, 1.1f));
        ModulationAxis composed = Modulation.ComposeModulation(mood, age);
        Check(composed.HasPitch && composed.Pitch == 0.8f, "mood pitch explicit wins", ref failures);
        Check(composed.HasVolume && composed.Volume == 1.2f, "age volume inherited", ref failures);
        Check(composed.HasJitter && composed.Jitter == (0.9f, 1.1f), "age jitter inherited", ref failures);
        ModulationAxis identity = Modulation.ComposeModulation(ModulationAxis.Identity, ModulationAxis.Identity);
        Check(!identity.HasPitch && !identity.HasVolume && !identity.HasJitter, "identity when nothing present", ref failures);
    }

    private static void AgeDefault(ref int failures)
    {
        // AgeTag 全 null = 全年龄；Select 结果不受 ctx.Age 影响。
        SqueakPoolRegistry s2 = Scenarios.BuildRegistry("S2-builtin-seed");
        ChainResult adult = s2.Select(new SelectionContext(Scenarios.RaceDomain, CoreActions.Call, AgeBucket.Adult, true, false), SimGate.All, new LcgRandom(7));
        ChainResult baby = s2.Select(new SelectionContext(Scenarios.RaceDomain, CoreActions.Call, AgeBucket.Baby, true, false), SimGate.All, new LcgRandom(7));
        Check(!adult.IsNone && !baby.IsNone && adult.SoundKey == baby.SoundKey && adult.Tier == baby.Tier, "age-neutral (all-age default), both actually selected", ref failures);
    }

    private static void AgePriority(ref int failures)
    {
        VoicePackEntry exactAndAll = Entry("age.test:US_Age", Scenarios.RaceDomain,
            Variant("Call", "US_All", null),
            Variant("Call", "US_Baby", AgeBucket.Baby));
        SqueakPoolRegistry registry = new(new[] { exactAndAll });
        ChainResult baby = registry.Select(Ctx(Scenarios.RaceDomain, CoreActions.Call, AgeBucket.Baby), SimGate.All, new LcgRandom(1));
        ChainResult child = registry.Select(Ctx(Scenarios.RaceDomain, CoreActions.Call, AgeBucket.Child), SimGate.All, new LcgRandom(1));
        Check(baby.SoundKey == "US_Baby" && child.SoundKey == "US_All", "age exact variant wins; missing exact falls to all-age", ref failures);

        VoicePackEntry exactOnly = Entry("age.test:US_ExactOnly", Scenarios.RaceDomain, Variant("Call", "US_BabyOnly", AgeBucket.Baby));
        SqueakPoolRegistry noMatch = new(new[] { exactOnly });
        ChainResult none = noMatch.Select(Ctx(Scenarios.RaceDomain, CoreActions.Call, AgeBucket.Child), SimGate.All, new LcgRandom(1));
        Check(none.IsNone, "age with neither exact nor all-age is not a candidate", ref failures);

        VoicePackEntry mutedExact = Entry("age.test:US_MutedExact", Scenarios.RaceDomain,
            Variant("Call", "US_AllPlayable", null),
            Variant("Call", "US_Baby_Muted", AgeBucket.Baby));
        SqueakPoolRegistry noCrossVariantFallback = new(new[] { mutedExact });
        ChainResult muted = noCrossVariantFallback.Select(Ctx(Scenarios.RaceDomain, CoreActions.Call, AgeBucket.Baby), SimGate.Partial, new LcgRandom(1));
        Check(muted.IsNone, "muted exact age does not fall through to all-age", ref failures);
    }

    /// <summary>M1：同 pack 多 all-age 变体按 ActionSoundSet.Weight 混抽；彩蛋开时普通+彩蛋都出现。</summary>
    private static void VariantWeightMixing(ref int failures)
    {
        VoicePackEntry samePack = Entry("variant.test:US_SamePack", Scenarios.RaceDomain,
            Variant("Call", "US_SamePack_Normal", null),
            Variant("Call", "US_SamePack_Egg", null, true));
        SqueakPoolRegistry registry = new(new[] { samePack });

        HashSet<string> enabled = new();
        for (int seed = 1; seed <= 200; seed++)
        {
            ChainResult result = registry.Select(Ctx(Scenarios.RaceDomain, CoreActions.Call, allowEggs: true), SimGate.All, new LcgRandom(seed));
            if (result.SoundKey == null) { Check(false, "same-pack variants enabled never none", ref failures); return; }
            enabled.Add(result.SoundKey);
        }
        Check(enabled.Contains("US_SamePack_Normal") && enabled.Contains("US_SamePack_Egg"),
            "same-pack normal+egg all-age variants both drawn when eggs enabled", ref failures);

        for (int seed = 1; seed <= 100; seed++)
        {
            ChainResult disabled = registry.Select(Ctx(Scenarios.RaceDomain, CoreActions.Call, allowEggs: false), SimGate.All, new LcgRandom(seed));
            if (disabled.SoundKey != "US_SamePack_Normal")
            {
                Check(false, "same-pack egg disabled always selects non-egg variant", ref failures);
                return;
            }
        }
        Check(true, "same-pack egg disabled filters egg before variant draw", ref failures);

        VoicePackEntry weighted = Entry("variant.test:US_Weighted", Scenarios.RaceDomain,
            new TestVariant("Call", new ActionSoundSet(new[] { "US_Weighted_Light" }, null, 1f)),
            new TestVariant("Call", new ActionSoundSet(new[] { "US_Weighted_Heavy" }, null, 3f)));
        SqueakPoolRegistry weightedRegistry = new(new[] { weighted });
        int heavy = 0;
        for (int seed = 1; seed <= 800; seed++)
        {
            ChainResult result = weightedRegistry.Select(Ctx(Scenarios.RaceDomain, CoreActions.Call), SimGate.All, new LcgRandom(seed));
            if (result.SoundKey == "US_Weighted_Heavy") heavy++;
        }
        double ratio = heavy / 800.0;
        Check(ratio > 0.6 && ratio < 0.85, "variant ActionSoundSet.Weight drives weighted draw: " + ratio.ToString("0.000"), ref failures);
    }

    private static void EggFiltering(ref int failures)
    {
        VoicePackEntry egg = Entry("egg.test:US_Egg", Scenarios.RaceDomain, Variant("Call", "US_EggOnly", null, true));
        SqueakPoolRegistry onlyEgg = new(new[] { egg });
        ChainResult disabled = onlyEgg.Select(Ctx(Scenarios.RaceDomain, CoreActions.Call, AgeBucket.Adult, false), SimGate.All, new LcgRandom(1));
        ChainResult enabled = onlyEgg.Select(Ctx(Scenarios.RaceDomain, CoreActions.Call, AgeBucket.Adult, true), SimGate.All, new LcgRandom(1));
        Check(disabled.IsNone && enabled.SoundKey == "US_EggOnly", "egg variant is excluded while disabled and admitted while enabled", ref failures);
        VoicePackEntry exactEggWithAllAge = Entry("egg.test:US_ExactEgg", Scenarios.RaceDomain,
            Variant("Call", "US_AllAgeNormal", null),
            Variant("Call", "US_BabyEgg", AgeBucket.Baby, true));
        SqueakPoolRegistry noEggAgeFallback = new(new[] { exactEggWithAllAge });
        ChainResult exactDisabled = noEggAgeFallback.Select(Ctx(Scenarios.RaceDomain, CoreActions.Call, AgeBucket.Baby, false), SimGate.All, new LcgRandom(1));
        Check(exactDisabled.IsNone, "disabled exact egg does not fall through to all-age", ref failures);

        VoicePackEntry normal = Entry("egg.test:US_Normal", Scenarios.RaceDomain, Variant("Call", "US_Normal", null));
        SqueakPoolRegistry mixed = new(new[] { egg, normal });
        int eggs = 0, normalCount = 0;
        for (int seed = 1; seed <= 400; seed++)
        {
            ChainResult result = mixed.Select(Ctx(Scenarios.RaceDomain, CoreActions.Call, AgeBucket.Adult, true), SimGate.All, new LcgRandom(seed));
            if (result.SoundKey == "US_EggOnly") eggs++;
            else if (result.SoundKey == "US_Normal") normalCount++;
        }
        double ratio = eggs / 400.0;
        Check(normalCount > 0 && ratio > 0.3 && ratio < 0.7, "enabled egg is an equal additive pool member", ref failures);
    }

    private static void PackWeight(ref int failures)
    {
        VoicePackEntry light = Entry("weight.test:US_Light", Scenarios.RaceDomain, 1f, Variant("Call", "US_Light", null));
        VoicePackEntry heavy = Entry("weight.test:US_Heavy", Scenarios.RaceDomain, 3f, Variant("Call", "US_Heavy", null));
        SqueakPoolRegistry registry = new(new[] { light, heavy });
        int heavyCount = 0;
        for (int seed = 1; seed <= 800; seed++)
        {
            ChainResult result = registry.Select(Ctx(Scenarios.RaceDomain, CoreActions.Call), SimGate.All, new LcgRandom(seed));
            if (result.SoundKey == "US_Heavy") heavyCount++;
        }
        double ratio = heavyCount / 800.0;
        Check(ratio > 0.65 && ratio < 0.85, "pack weight uses cumulative weighted draw: " + ratio.ToString("0.000"), ref failures);

        VoicePackEntry invalid = Entry("weight.test:US_Invalid", Scenarios.RaceDomain, 0f, Variant("Call", "US_Invalid", null));
        SqueakPoolRegistry rejectsInvalid = new(new[] { invalid });
        ChainResult none = rejectsInvalid.Select(Ctx(Scenarios.RaceDomain, CoreActions.Call), SimGate.All, new LcgRandom(1));
        Check(none.IsNone, "nonpositive direct pack weight is rejected", ref failures);
    }

    private static void SelectInvalidGuards(ref int failures)
    {
        SqueakPoolRegistry registry = Scenarios.BuildRegistry("S2-builtin-seed");
        ChainResult nullKey = registry.Select(new SelectionContext(Scenarios.RaceDomain, null!, AgeBucket.Adult, false, false), SimGate.All, new LcgRandom(1));
        Check(nullKey.IsNone, "null ActionKey returns None", ref failures);
        ChainResult whitespaceKey = registry.Select(new SelectionContext(Scenarios.RaceDomain, "   ", AgeBucket.Adult, false, false), SimGate.All, new LcgRandom(1));
        Check(whitespaceKey.IsNone, "whitespace ActionKey returns None", ref failures);
    }



    /// <summary>Independent Eat values replace the retired boolean/fail-open rule.</summary>
    private static void EatOccurrenceRules(ref int failures)
    {
        foreach (EatPhase phase in Enum.GetValues(typeof(EatPhase)))
        foreach (EatNutritionScope nutrition in Enum.GetValues(typeof(EatNutritionScope)))
        foreach (EatDrugScope drug in Enum.GetValues(typeof(EatDrugScope)))
            Check(new BehaviorValues { Phase = phase, NutritionScope = nutrition, DrugScope = drug }.Valid,
                "Eat three axes are independently legal: " + phase + "/" + nutrition + "/" + drug, ref failures);
        Check(!new BehaviorValues { Phase = (EatPhase)99 }.Valid, "invalid explicit phase rejected", ref failures);
        Check(!new BehaviorValues { Phase = EatPhase.WholeProcess }.ApplicableTo("NonPawn"), "Pawn Eat fields never apply to NonPawn", ref failures);
    }


    private static void PerRacePoolIsolation(ref int failures)
    {
        SqueakPoolRegistry registry = Scenarios.BuildRegistry("S7-two-races");
        DomainPool? raceAPool = registry.PoolFor(Scenarios.RaceDomain);
        DomainPool? raceBPool = registry.PoolFor(Scenarios.RaceBDomain);
        Check(raceAPool != null && raceAPool.Entries.Count == 1 && raceAPool.Entries[0].PackKey == Scenarios.RacePackA,
            "per-race RaceA pool holds only RaceA pack", ref failures);
        Check(raceBPool != null && raceBPool.Entries.Count == 1 && raceBPool.Entries[0].PackKey == Scenarios.RacePackB,
            "per-race RaceB pool holds only RaceB pack", ref failures);

        // RaceA 查询绝不返回 RaceB 包键（多种子）。
        for (int seed = 1; seed <= 40; seed++)
        {
            ChainResult result = registry.Select(Ctx(Scenarios.RaceDomain, CoreActions.Call, allowEggs: false), SimGate.All, new LcgRandom(seed));
            if (result.PoolStableKey != null && result.PoolStableKey.StartsWith("us.test:US_Pack_RaceB", StringComparison.Ordinal))
            {
                Check(false, "per-race RaceA query leaked RaceB pack: " + result.PoolStableKey, ref failures);
                return;
            }
        }

        // RaceB 查询只返回 RaceB 包键。
        for (int seed = 1; seed <= 40; seed++)
        {
            ChainResult fallback = registry.Select(Ctx(Scenarios.RaceBDomain, CoreActions.Call, allowEggs: false), SimGate.All, new LcgRandom(seed));
            if (fallback.PoolStableKey != Scenarios.RacePackB || (fallback.SoundKey != null && !fallback.SoundKey.StartsWith(Scenarios.RacePackB, StringComparison.Ordinal)))
            {
                Check(false, "per-race RaceB must resolve only RaceB pack", ref failures);
                return;
            }
        }

        // 未知 race 保持静默。
        SqueakPoolRegistry raceAOnly = new(new[]
        {
            ScenariosEntry(Scenarios.RacePackA, Scenarios.RaceDomain, sounds: 1),
        });
        ChainResult noLeak = raceAOnly.Select(Ctx(Scenarios.RaceBDomain, CoreActions.Call, allowEggs: false), SimGate.All, new LcgRandom(1));
        Check(noLeak.IsNone, "per-race RaceB query never falls through to RaceA pool", ref failures);

        // xeno 子域隔离：RaceA+Xeno 池只在 RaceA+Xeno 域可见；RaceB+Xeno 查询不得命中。
        AudioDomain raceAXeno = new(Scenarios.RaceA, Scenarios.XenoA);
        AudioDomain raceBXeno = new(Scenarios.RaceB, Scenarios.XenoA);
        SqueakPoolRegistry xenoIsolated = new(new[]
        {
            ScenariosEntry("us.test:US_RaceA_Xeno", raceAXeno, sounds: 1),
            ScenariosEntry("us.test:US_RaceB_Xeno", raceBXeno, sounds: 1),
        });
        ChainResult bx = xenoIsolated.Select(Ctx(raceBXeno, CoreActions.Call, allowEggs: false), SimGate.All, new LcgRandom(2));
        Check(bx.PoolStableKey == "us.test:US_RaceB_Xeno", "per-race RaceB+xeno resolves its exact pool", ref failures);
        ChainResult ax = xenoIsolated.Select(Ctx(raceAXeno, CoreActions.Call, allowEggs: false), SimGate.All, new LcgRandom(2));
        Check(ax.PoolStableKey == "us.test:US_RaceA_Xeno", "per-race RaceA+xeno resolves its exact pool", ref failures);
    }

    /// <summary>平等路由显式断言：同输入仅换 race（数据对称注入）→ tier 链一致；结果各落在自己的 pack。</summary>
    private static void EqualRouting(ref int failures)
    {
        SqueakPoolRegistry registry = Scenarios.BuildRegistry("S7-two-races");
        for (int seed = 1; seed <= 40; seed++)
        {
            ChainResult a = registry.Select(Ctx(Scenarios.RaceDomain, CoreActions.Call, allowEggs: false), SimGate.All, new LcgRandom(seed));
            ChainResult b = registry.Select(Ctx(Scenarios.RaceBDomain, CoreActions.Call, allowEggs: false), SimGate.All, new LcgRandom(seed));
            if (a.Tier != b.Tier)
            {
                Check(false, "equal routing tier mismatch seed " + seed + ": " + a.Tier + " vs " + b.Tier, ref failures);
                return;
            }
            if (a.PoolStableKey != null && !a.PoolStableKey.StartsWith(Scenarios.RacePackA, StringComparison.Ordinal))
            {
                Check(false, "equal routing RaceA resolved foreign pack: " + a.PoolStableKey, ref failures);
                return;
            }
            if (b.PoolStableKey != null && !b.PoolStableKey.StartsWith(Scenarios.RacePackB, StringComparison.Ordinal))
            {
                Check(false, "equal routing RaceB resolved foreign pack: " + b.PoolStableKey, ref failures);
                return;
            }
        }
        Check(true, "equal routing: same input with only race swapped yields same tier chain and own-pack resolution", ref failures);
    }



    // ---- helpers ----

    private static SelectionContext Ctx(AudioDomain domain, string action, AgeBucket age = AgeBucket.Adult, bool allowEggs = false)
        => new(domain, ActionKeyMirror.FrozenId(action), age, false, allowEggs);

    private static IEnumerable<int> Range(int from, int count) { for (int i = from; i < from + count; i++) yield return i; }

    private readonly struct TestVariant
    {
        public readonly string ActionKey;
        public readonly ActionSoundSet Set;

        public TestVariant(string actionKey, ActionSoundSet set)
        {
            ActionKey = ActionKeyMirror.FrozenId(actionKey);
            Set = set;
        }
    }

    private static TestVariant Variant(string actionKey, string soundKey, AgeBucket? ageTag, bool isEgg = false)
        => new(ActionKeyMirror.FrozenId(actionKey), new ActionSoundSet(new[] { soundKey }, ageTag, 1f, isEgg));

    private static VoicePackEntry Entry(string packKey, AudioDomain domain, params TestVariant[] variants)
        => Entry(packKey, domain, 1f, variants);

    private static VoicePackEntry Entry(string packKey, AudioDomain domain, float weight, params TestVariant[] variants)
    {
        Dictionary<string, IReadOnlyList<ActionSoundSet>> actions = new();
        foreach (TestVariant variant in variants)
        {
            if (!actions.TryGetValue(variant.ActionKey, out IReadOnlyList<ActionSoundSet>? existing))
            {
                actions.Add(variant.ActionKey, new[] { variant.Set });
                continue;
            }
            List<ActionSoundSet> merged = new(existing) { variant.Set };
            actions[variant.ActionKey] = merged;
        }
        return new VoicePackEntry(packKey, domain, weight, actions);
    }

    public static VoicePackEntry ScenariosEntry(string packKey, AudioDomain domain, int sounds = 2)
    {
        Dictionary<string, IReadOnlyList<ActionSoundSet>> actions = new();
        for (int i = 0; i < ActionKeyMirror.Count; i++)
        {
            string action = CoreActions.All[i];
            string actionName = ActionKeyMirror.For(action);
            List<string> keys = new(sounds);
            for (int s = 0; s < sounds; s++) keys.Add(packKey + "_" + actionName + "_" + s);
            actions[action!] = new[] { new ActionSoundSet(keys, null, 1f) };
        }
        return new VoicePackEntry(packKey, domain, 1f, actions);
    }

    private static VoicePackEntry MutedEntry(string packKey, AudioDomain domain)
    {
        Dictionary<string, IReadOnlyList<ActionSoundSet>> actions = new();
        for (int i = 0; i < ActionKeyMirror.Count; i++)
        {
            string action = CoreActions.All[i];
            string actionName = ActionKeyMirror.For(action);
            actions[action!] = new[] { new ActionSoundSet(new[] { packKey + "_" + actionName + "_Muted" }, null, 1f) };
        }
        return new VoicePackEntry(packKey, domain, 1f, actions);
    }
}
