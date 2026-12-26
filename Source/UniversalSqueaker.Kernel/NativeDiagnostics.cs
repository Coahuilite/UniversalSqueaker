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
    internal string InstanceId => owner.Subject;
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
            data.Details = "runtimeDomain=" + Runtime.Id + " " + data.Details;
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
                ? "interactionIntervalSeconds" : "simulationIntervalTicks"), Source("volume"), seconds, ticks);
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
        return new(InstanceId, label, requestedAction.Length != 0 && lastEvent != null
            ? lastEvent : DescribeDecision(), lastEvent);
    }
}

public static partial class SqueakerRuntime
{
    internal static bool WantsDetails(Pawn pawn)
    {
        if (!SqueakLog.ShouldEmitDev) return false;
        var subject = new NativeSubject(pawn);
        foreach (var runtime in Domains)
            if (runtime.Accepts(pawn) && FindNativeSession(runtime, subject, false)?.WantsDetails != false)
                return true;
        return false;
    }

    internal static A.SettingsInstances ObservedInstances(string query)
    {
        const int limit = 100;
        var rows = new List<A.SettingsInstance>();
        if (!GameRuntime.IsOwnerThread || resetting || !InCurrentGame) return new(rows.AsReadOnly(), false);
        query = query?.Trim() ?? "";
        var observed = sessions.Values.Where(s => s.Runtime.Id == KernelComposition.PackageId && s.HasEvaluation);
        // The full displayed ID still finds an older Pawn/1 among many newer Pawn/1… rows.
        var ordered = query.Length == 0 ? observed.OrderByDescending(s => s.EvaluationOrder)
            : observed.OrderByDescending(s => s.InstanceId.Equals(query, StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(s => s.EvaluationOrder);
        foreach (var session in ordered)
        {
            var row = session.Describe();
            if (query.Length != 0 && !Matches(row)) continue;
            if (rows.Count == limit) return new(rows.AsReadOnly(), true);
            rows.Add(row);
        }
        return new(rows.AsReadOnly(), false);

        // Use the values themselves. A record's generated text includes member names
        // such as DefName, which used to make a search for "Name" match every row.
        bool Has(string? value) => value?.Contains(query, StringComparison.OrdinalIgnoreCase) == true;
        bool Matches(A.SettingsInstance row) => Has(row.Label) || Has(row.Id)
            || Recorded(row.Latest) || row.LastEvent is { } previous && previous != row.Latest && Recorded(previous);
        bool Recorded(A.SettingsDecision d) => Has(d.Action) || Has(d.Target.DefName) || Has(d.Target.Child)
            || Has(d.SourceDomain) || Has(d.Tier) || Has(d.Pack) || Has(d.Entry) || Has(d.Sound)
            || Has(d.Reason) || Has(d.Result) || Has(d.ReceiptReason)
            || Has(d.IntervalSource) || Has(d.VolumeSource) || Has(d.Tick.ToString())
            || Has(d.Ticks?.ToString()) || Has(d.Seconds?.ToString());
    }
}

internal sealed partial class SettingsSession
{
    public A.SettingsInstances Instances(string query) => SqueakerRuntime.ObservedInstances(query);
}
