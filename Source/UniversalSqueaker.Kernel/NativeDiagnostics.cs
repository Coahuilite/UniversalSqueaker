extern alias author;
using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld.Planet;
using UniversalSqueaker.Responses;
using Verse;
using Verse.Sound;
using A = author::UniversalSqueaker;

namespace UniversalSqueaker;

public abstract partial class NativeResponseAdapter
{
    private static long nextEvaluationOrder;
    private int attempts;
    private long suppressed;
    private double until;
    private A.SettingsDecision? lastEvent;
    internal long EvaluationOrder { get; private set; }
    internal bool HasActiveSlot => owner.ActiveAction.Length != 0;
    internal bool WantsDetails => SqueakLog.ShouldEmitDev && (attempts < 64 || UsInteractionObservation.RealtimeSeconds >= until);

    // Limit detailed output per actual owner, independently of its def, pack or map.
    private void RecordOutcome(SoundDef? _, PlaybackRequest? request)
    {
        // A later state poll can be silent. Keep the most recent event separately while this
        // instance lives, even with logging off. Never re-evaluate a fact or draw a sound here.
        if (requestedAction.Length != 0) lastEvent = DescribeDecision();
        if (!SqueakLog.ShouldEmitDev) { attempts = 0; until = 0; suppressed = 0; return; }
        double now = UsInteractionObservation.RealtimeSeconds;
        long previous = 0;
        if (now >= until)
        {
            previous = suppressed;
            attempts = 0; suppressed = 0; until = now + 60;
        }
        if (attempts >= 64) { suppressed++; return; }
        ++attempts;
        SqueakLog.TryKernelResponse(() =>
        {
            var data = CaptureResponseLog();
            data.RateSuppressed = previous;
            data.RateWindowUntil = until;
            return data;
        }, attempts == 64);
    }

    private A.SettingsDecision DescribeDecision()
    {
        var kind = Instance switch
        {
            Pawn => A.SettingsKind.Pawn,
            WorldObject => A.SettingsKind.WorldObject,
            _ => A.SettingsKind.Thing
        };
        string action = string.IsNullOrEmpty(LastOutcome.Action) ? requestedAction : LastOutcome.Action;
        string Source(string field) => effectiveActions.TryGetValue(action, out var effective)
            && effective.Origins.TryGetValue(field, out var source) ? source : "";
        // These are the intervals remaining immediately after settlement, not a prediction of
        // the next dispatch. In particular a paused game tick is not a stopped interaction clock.
        double? seconds = null;
        long? ticks = null;
        if (observedInteraction is { } click && decisionInteractionUntil is { } end && double.IsFinite(end))
            seconds = Math.Max(0, end - click.MonotonicSeconds);
        else if (!observedInteraction.HasValue && decisionObservation is { } decision && decision.Action == action)
        {
            long deadline = decision.ChecksShared ? Math.Max(decision.SharedDeadline, decision.ActionDeadline) : decision.ActionDeadline;
            if (deadline > lastObservation) ticks = deadline - lastObservation;
        }
        return new(new(kind, observedRace, observedChild), lastObservation, action, LastOutcome.Reason,
            LastOutcome.Receipt?.Result.ToString() ?? "NotRequested", LastOutcome.Receipt?.Reason ?? "",
            lastRequest?.Audio.SourceDomain.ToString() ?? "", lastRequest?.Audio.SourceTier?.ToString() ?? "",
            lastRequest?.Audio.PackKey ?? "", lastRequest?.Audio.EntryKey ?? "",
            lastRequest?.Audio.AudioId ?? "", Source(observedInteraction.HasValue
                ? "interactionIntervalSeconds" : "simulationIntervalTicks"), Source("volume"), seconds, ticks,
            observedVoice, observedByName);
    }

    internal A.SettingsInstance Describe()
    {
        string label = Instance switch
        {
            Pawn p => p.LabelShort,
            Thing t => t.def.LabelCap.ToString(),
            WorldObject w => w.def.LabelCap.ToString(),
            _ => NativeLabel
        };
        return new(owner.Subject, label, requestedAction.Length != 0 && lastEvent != null
            ? lastEvent : DescribeDecision(), lastEvent, DescribePawn());
    }
}

public static partial class SqueakerRuntime
{
    internal static bool WantsDetails(Pawn pawn) => FindSession(pawn)?.WantsDetails ?? SqueakLog.ShouldEmitDev;

    internal static A.SettingsInstances ObservedInstances(string query)
    {
        const int limit = 100;
        var rows = new List<A.SettingsInstance>();
        if (!GameRuntime.IsOwnerThread || resetting || !InCurrentGame) return new(rows.AsReadOnly(), false);
        foreach (var session in sessions.Values.Where(s => s.HasEvaluation).OrderByDescending(s => s.EvaluationOrder))
        {
            var row = session.Describe();
            if (!string.IsNullOrWhiteSpace(query) &&
                !string.Join(" ", row.Label, row.Id, row.Latest, row.LastEvent)
                    .Contains(query.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
            if (rows.Count == limit) return Result(true);
            rows.Add(row);
        }
        return Result(false);

        A.SettingsInstances Result(bool truncated) => new(rows.AsReadOnly(), truncated)
        {
            Names = active?.Voices?.Names(query) ?? Array.Empty<A.NamedVoice>()
        };
    }
}

internal sealed partial class SettingsSession
{
    public A.SettingsInstances Instances(string query) => SqueakerRuntime.ObservedInstances(query);
}
