using System;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using HarmonyLib;
using Verse;
using UniversalSqueaker.Responses;

namespace UniversalSqueaker;

/// <summary>Required native event seams. One missing implementation isolates that capability.</summary>
internal static class UsPawnEventObservation
{
    internal static readonly MethodInfo? Wounded = AccessTools.Method(typeof(Pawn), "PostApplyDamage", new[] { typeof(DamageInfo), typeof(float) });
    internal static readonly MethodInfo? Death = AccessTools.Method(typeof(Pawn), "Kill", new[] { typeof(DamageInfo?), typeof(Hediff) });
    internal static readonly MethodInfo? Equip = AccessTools.Method(typeof(Pawn_EquipmentTracker), "Notify_EquipmentAdded", new[] { typeof(ThingWithComps) });
    internal static readonly MethodInfo? Draft = AccessTools.Method(typeof(Pawn), "GetGizmos", Type.EmptyTypes);
    private const string MentalBreak = "us.core/MentalBreakEvent";
    private static readonly (string Key, MethodInfo? Target, string Name)[] seams =
    {
        ("us.core/WoundedEvent", Wounded, "Pawn.PostApplyDamage(DamageInfo,float)"),
        ("us.core/DeathEvent", Death, "Pawn.Kill(DamageInfo?,Hediff)"),
        ("us.core/EquipEvent", Equip, "Pawn_EquipmentTracker.Notify_EquipmentAdded(ThingWithComps)"),
        ("us.core/DraftEvent", Draft, "Pawn.GetGizmos()"),
        ("us.core/UndraftEvent", Draft, "Pawn.GetGizmos()"),
        BreakTarget("MentalBreakWorker"), BreakTarget("MentalBreakWorker_Catatonic"),
        BreakTarget("MentalBreakWorker_RunWild"), BreakTarget("MentalBreakWorker_WildDecree")
    };
    internal static IEnumerable<MethodBase> MentalBreakTargets
        => seams.Where(x => x.Key == MentalBreak && x.Target != null).Select(x => (MethodBase)x.Target!);
    private static (string, MethodInfo?, string) BreakTarget(string type)
    {
        Type? resolved = AccessTools.TypeByName("Verse.AI." + type) ?? AccessTools.TypeByName("RimWorld." + type);
        var target = resolved == null ? null : AccessTools.DeclaredMethod(resolved, "TryStart", new[] { typeof(Pawn), typeof(string), typeof(bool) });
        return (MentalBreak, target, type + ".TryStart(Pawn,string,bool)");
    }
    private static readonly HashSet<string> reported = new(StringComparer.Ordinal);
    internal static bool Available(string key)
    {
        // One working target suffices for a multi-hook event. Other fact providers are independent.
        bool declared = false;
        foreach (var seam in seams)
        {
            if (seam.Key != key) continue;
            if (seam.Target != null) return true;
            declared = true;
        }
        return !declared;
    }
    internal static IEnumerable<FactDiagnostic> Diagnostics { get; } = Array.AsReadOnly(seams.Where(x => x.Target == null)
        .Select(x => new FactDiagnostic(x.Key, "PawnEventObservation", "MissingTarget:" + x.Name)).ToArray());
    internal static bool Prepare(string key)
    {
        foreach (var item in Diagnostics)
            if (item.Key == key && reported.Add(key + item.Reason)) SqueakLog.CapabilityUnavailableKnown("PawnEventObservation", key, item.Reason);
        return Available(key);
    }
}
