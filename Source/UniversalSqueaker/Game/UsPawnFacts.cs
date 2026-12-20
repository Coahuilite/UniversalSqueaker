using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;
using UniversalSqueaker.Authoring;
using UniversalSqueaker.Responses;

namespace UniversalSqueaker;

/// <summary>One capture at the real opportunity/notification. No decisions, clocks or random draws.</summary>
internal static class UsPawnFacts
{
    // Only the official vocabulary is fixed. Availability and truth belong to each observation.
    private static readonly (string Action, string Fact, bool IsEvent)[] builtIns = BuiltInPawnContracts.CandidateOrder
        .Select(key => (key, BuiltInPawnContracts.FactKey(key), BuiltInPawnContracts.IsEvent(key))).ToArray();

    internal static FactSnapshot CaptureSnapshot(DefinitionCatalog catalog, Pawn pawn, string? eventKey)
    {
        var facts = Capture(pawn, eventKey, out var diagnostics, catalog.FactKeys.Count());
        return catalog.CaptureOwned(SqueakerRuntime.SubjectKey(pawn), facts, diagnostics, null);
    }

    internal static Dictionary<string, Truth> Capture(Pawn pawn, string? eventKey)
        => Capture(pawn, eventKey, out _);

    internal static Dictionary<string, Truth> Capture(Pawn pawn, string? eventKey, out IReadOnlyList<FactDiagnostic> diagnostics,
        int factCount = 0)
    {
        var result = new Dictionary<string, Truth>(Math.Max(factCount, builtIns.Length), StringComparer.Ordinal);
        foreach (var entry in builtIns)
            result[entry.Fact] = UsPawnEventObservation.Available(entry.Fact) && entry.IsEvent
                ? Yes(entry.Action == eventKey) : Truth.Unknown;
        // No complete observer means missing implementation, not evidence of an accepted selection.
        if (!UsSelectObservation.Ready) result[UsSelectObservation.FactKey] = Truth.Unknown;
        if (!UsAttackObservation.Ready) result["us.core/AttackEvent"] = Truth.Unknown;
        var job = pawn.CurJob;
        var driver = pawn.jobs?.curDriver;
        result["us.core/SleepState"] = driver == null ? Truth.Unknown : Yes(driver.asleep);
        result["us.core/MoveState"] = pawn.pather == null ? Truth.Unknown : Yes(pawn.pather.Moving);
        result["us.core/WorkState"] = UsWorkObservation.Capture(pawn, out var workDiagnostic);
        var capturedDiagnostics = new List<FactDiagnostic>(UsSelectObservation.Diagnostics);
        capturedDiagnostics.AddRange(UsIngestionObservation.Diagnostics);
        capturedDiagnostics.AddRange(UsAttackObservation.Diagnostics);
        capturedDiagnostics.AddRange(UsPawnEventObservation.Diagnostics);
        if (workDiagnostic.HasValue) capturedDiagnostics.Add(workDiagnostic.Value);
        diagnostics = capturedDiagnostics.Count == 0 ? Array.Empty<FactDiagnostic>() : capturedDiagnostics.AsReadOnly();
        result["us.core/JoyState"] = Yes(job?.def?.joyKind != null);
        string name = job?.def?.defName ?? "";
        result["us.core/SocialState"] = Yes(job?.def?.joyKind == JoyKindDefOf.Social
            || name == "StandAndBeSociallyActive" || name == "GotoAndBeSociallyActive" || name == "Lovin");
        // IsIdle is a positive JobTag observation. Wait_Combat/isIdle alone is not sufficient.
        result["us.core/CallState"] = pawn.mindState == null || pawn.pather == null ? Truth.Unknown
            : Yes(pawn.mindState.IsIdle && !pawn.pather.Moving && (name == "Wait" || name == "Wait_Wander"));
        UsIngestionObservation.Capture(pawn, result);
        result[EatPolicy.Result] = UsIngestionObservation.Ingested == null ? Truth.Unknown : Yes(eventKey == EatPolicy.Result);
        result["us.core/ActiveCommand"] = Yes(job?.playerForced == true && pawn.IsPlayerControlled);
        result["us.core/PlayerControlled"] = Yes(pawn.IsPlayerControlled);
        result["us.core/Awake"] = pawn.health == null ? Truth.Unknown : Yes(pawn.Awake());
        result["us.core/NotDowned"] = pawn.health == null ? Truth.Unknown : Yes(!pawn.Downed);
        result["us.core/PlayerEquipCommand"] = Yes(pawn.IsPlayerControlled && job?.playerForced == true && job.def == JobDefOf.Equip);
        result["us.core/Responsive"] = pawn.health == null ? Truth.Unknown : Yes(!pawn.Downed && pawn.Awake());
        result["us.core/HasCurrentInjury"] = pawn.health?.hediffSet == null ? Truth.Unknown
            : Yes(pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().Any(x => x.Severity > 0));
        result["us.core/BiotechAvailable"] = Yes(ModsConfig.BiotechActive);
        return result;
    }
    private static Truth Yes(bool value) => value ? Truth.True : Truth.False;
}
