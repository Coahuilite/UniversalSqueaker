using System;
using System.Collections.Generic;
using UniversalSqueaker;
using UniversalSqueaker.Kernel;

namespace UniversalSqueaker.KernelTests;

/// <summary>Ordinary tier fallback (Xenotype -> Race -> None) and random-draw consumption checks.</summary>
public static class OrdinaryTierDrawRegression
{
    private const string Act = CoreActions.Call;

    private const string XenoPackKey = "us.regression:XenoPack";
    private const string RacePackKey = "us.regression:RacePack";
    private const string XenoSound = "US_REG_Xeno_Call";
    private const string XenoSound0 = "US_REG_Xeno_Call_0";
    private const string XenoSound1 = "US_REG_Xeno_Call_1";
    private const string RaceSound = "US_REG_Race_Call";

    public static void RunAll(ref int failures)
    {
        SingleLayer(ref failures);
        GateRejectsLayer(ref failures);
        InLayerConsumptionUnchanged(ref failures);
    }

    private static readonly (bool X, bool R, double Roll, int Draws, ChainTier? Tier, string? Sound, string? Pool)[] SingleLayerTable =
    {
        // 00 no layer: None without consuming a roll.
        (false, false, 0.0, 0, null, null, null),
        (false, false, 0.9999, 0, null, null, null),
        // 10 xeno only: sole non-empty layer returns directly without drawing.
        (true, false, 0.0, 0, ChainTier.XenotypePack, XenoSound, XenoPackKey),
        (true, false, 0.9999, 0, ChainTier.XenotypePack, XenoSound, XenoPackKey),
        // 01 race only: sole non-empty layer returns directly without drawing.
        (false, true, 0.0, 0, ChainTier.RacePack, RaceSound, RacePackKey),
        (false, true, 0.9999, 0, ChainTier.RacePack, RaceSound, RacePackKey),
    };

    private static void SingleLayer(ref int failures)
    {
        foreach ((bool x, bool r, double roll, int draws, ChainTier? tier, string? sound, string? pool) in SingleLayerTable)
        {
            SqueakPoolRegistry registry = Layers(x, r);
            string label = "combo " + Bit(x) + Bit(r) + " roll=" + roll.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture);
            Expect(label, registry, Scenarios.XenoDomain, AllowAll, new[] { roll }, draws, tier, sound, pool, ref failures);
        }
    }

    private static void GateRejectsLayer(ref int failures)
    {
        SqueakPoolRegistry full = Layers(true, true);
        Expect("prefer xeno", full, Scenarios.XenoDomain, AllowAll, new[] { 0.0 }, 0, ChainTier.XenotypePack, XenoSound, XenoPackKey, ref failures);
        Expect("xeno denied -> race", full, Scenarios.XenoDomain, new DenyGate(XenoSound), new[] { 0.0 }, 0, ChainTier.RacePack, RaceSound, RacePackKey, ref failures);
        var denyAll = new DenyGate(XenoSound, RaceSound);
        Expect("gate-deny-all -> None, no draw", full, Scenarios.XenoDomain, denyAll, new[] { 0.0 }, 0, null, null, null, ref failures);
    }

    private static void InLayerConsumptionUnchanged(ref int failures)
    {
        // Sole playable layer consumes only its in-layer draw, never an extra tier draw.
        SqueakPoolRegistry onlyXeno = new(new[]
        {
            Pack(XenoPackKey, Scenarios.XenoDomain, XenoSound0, XenoSound1)
        });
        Expect("single playable layer consumes only in-layer draw", onlyXeno, Scenarios.XenoDomain, AllowAll, new[] { 0.5 }, 1, ChainTier.XenotypePack, XenoSound1, XenoPackKey, ref failures);
    }

    private static readonly ISoundGate AllowAll = new DenyGate();

    private static string Bit(bool value) => value ? "1" : "0";

    private static SqueakPoolRegistry Layers(bool xeno, bool race)
    {
        List<VoicePackEntry> entries = new();
        if (xeno) entries.Add(Pack(XenoPackKey, Scenarios.XenoDomain, XenoSound));
        if (race) entries.Add(Pack(RacePackKey, Scenarios.RaceDomain, RaceSound));
        return new SqueakPoolRegistry(entries);
    }

    private static VoicePackEntry Pack(string packKey, AudioDomain domain, params string[] soundKeys)
    {
        Dictionary<string, IReadOnlyList<ActionSoundSet>> actions = new();
        actions[Act!] = new[] { new ActionSoundSet(soundKeys, null, 1f) };
        return new VoicePackEntry(packKey, domain, 1f, actions);
    }

    private sealed class DenyGate : ISoundGate
    {
        private readonly string[] denied;

        public DenyGate(params string[] denied) => this.denied = denied ?? Array.Empty<string>();

        public bool Playable(string soundKey, SelectionContext ctx)
        {
            if (soundKey == null) return false;
            foreach (string key in denied)
                if (string.Equals(key, soundKey, StringComparison.Ordinal)) return false;
            return true;
        }
    }

    private sealed class ScriptedRolls : IRollSource
    {
        private readonly double[] script;
        private int index;

        public ScriptedRolls(double[] script) => this.script = script ?? Array.Empty<double>();

        public int Consumed => index;
        public bool Overflowed => index > script.Length;

        public double Next01()
        {
            double value = index < script.Length ? script[index] : 0.0;
            index++;
            return value;
        }
    }

    private static void Expect(string label, SqueakPoolRegistry registry, AudioDomain domain, ISoundGate gate,
        double[] script, int expectedConsumed, ChainTier? expectedTier, string? expectedKey, string? expectedPool, ref int failures)
    {
        ScriptedRolls rolls = new(script);
        SelectionContext ctx = new(domain, Act!, AgeBucket.Adult, false, false);
        ChainResult result = registry.Select(ctx, gate, rolls);
        bool ok = result.Tier == expectedTier
            && string.Equals(result.SoundKey, expectedKey, StringComparison.Ordinal)
            && string.Equals(result.PoolStableKey, expectedPool, StringComparison.Ordinal)
            && rolls.Consumed == expectedConsumed
            && !rolls.Overflowed;
        if (ok)
        {
            Console.WriteLine("  ok: " + label);
            return;
        }
        Console.Error.WriteLine("  FAIL: " + label
            + " [expected " + Describe(expectedTier) + "/" + Describe(expectedKey) + "/" + Describe(expectedPool) + "/draws=" + expectedConsumed
            + " | actual " + Describe(result.Tier) + "/" + Describe(result.SoundKey) + "/" + Describe(result.PoolStableKey)
            + "/draws=" + rolls.Consumed + (rolls.Overflowed ? "+script-overflow" : "") + "]");
        failures++;
    }

    private static string Describe(string? value) => value ?? "-";
    private static string Describe(ChainTier? tier) => tier?.ToString() ?? "-";
}
