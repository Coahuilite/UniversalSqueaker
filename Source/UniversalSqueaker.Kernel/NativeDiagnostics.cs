using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld.Planet;
using UniversalSqueaker.Responses;
using UniversalSqueaker.Sdk;
using Verse;
using Verse.Sound;

namespace UniversalSqueaker;

public abstract partial class NativeResponseAdapter
{
    private static long nextEvaluationOrder;
    private ResponseTraceThrottle throttle;
    private UsDecision? lastEvent;
    internal string InstanceId => owner.Subject;
    internal long EvaluationOrder { get; private set; }
    internal bool HasActiveSlot => owner.ActiveAction.Length != 0;
    internal bool WantsDetails => Runtime.TraceEnabled && SqueakLog.ShouldEmitDev
        && throttle.CanEmit(UsInteractionObservation.RealtimeSeconds)
        && (observedRace.Length == 0 || HasAssignedAudioPack(Runtime.Configuration));

    private bool HasAssignedAudioPack(BehaviorConfiguration? active)
    {
        if (active == null || string.IsNullOrEmpty(observedRace)) return false;
        if (Instance is Pawn)
        {
            if (active.HasAnySelectedPack(Kernel.AudioDomains.RaceOnly(observedRace))) return true;
            return !string.IsNullOrEmpty(observedChild)
                && active.HasAnySelectedPack(new Kernel.AudioDomain(new Kernel.RaceKey(observedRace), new Kernel.XenotypeKey(observedChild)));
        }
        string family = Instance is WorldObject ? "WorldObject" : "Thing";
        return active.HasAnySelectedPack(Kernel.AudioDomain.NativeObject(family, observedRace));
    }

    private string FormatCompactDetails()
    {
        var text = new System.Text.StringBuilder(128);
        text.Append(FormattableString.Invariant(
            $"runtimeDomain={Runtime.Id} volume={Runtime.Configuration.SystemVolume:R} frequency={Runtime.Configuration.Activity:R} distance={Runtime.Distance.min:R}..{Runtime.Distance.max:R}"));
        if (state.LastGate.Length != 0)
            text.Append(" gate=").Append(state.LastGate);
        if (draws.Count != 0)
        {
            text.Append(" rolls=");
            for (int i = 0; i < draws.Count; i++)
            {
                if (i != 0) text.Append(',');
                text.Append(draws[i].Key).Append(':').Append(draws[i].Value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
            }
        }
        if (LastOutcome.Diagnostics is { Count: > 0 } diags)
        {
            text.Append(" missing=");
            for (int i = 0; i < diags.Count; i++)
            {
                if (i != 0) text.Append(',');
                text.Append(diags[i].Key).Append(':').Append(MissingReason(diags[i]));
            }
        }
        return text.ToString();
    }

    // Limit detailed output per actual owner, independently of its def, pack or map.
    private void RecordOutcome(SoundDef? _, PlaybackRequest? request)
    {
        // A later state poll can be silent. Keep the most recent event separately while this
        // instance lives, even with logging off. Never re-evaluate a fact or draw a sound here.
        if (requestedAction.Length != 0) lastEvent = DescribeDecision();
        if (!Runtime.TraceEnabled || !SqueakLog.ShouldEmitDev) { throttle.Reset(); return; }
        bool hasReceipt = LastOutcome.Receipt != null;
        if (!hasReceipt && !HasAssignedAudioPack(configuration ?? Runtime.Configuration))
        {
            throttle.Reset();
            return;
        }
        bool isEvent = requestedAction.Length != 0 || observedInteraction.HasValue;
        string? diagnosticIdentity = null;
        if (!isEvent && !hasReceipt && LastOutcome.Diagnostics is { Count: > 0 } diags)
        {
            diagnosticIdentity = diags.Count == 1
                ? string.Concat(diags[0].Key, "|", diags[0].Reason, "|", diags[0].Provider)
                : string.Join(";", diags.Select(d => string.Concat(d.Key, "|", d.Reason, "|", d.Provider)));
        }
        if (!throttle.TryBeginEmit(
            UsInteractionObservation.RealtimeSeconds,
            isEvent,
            hasReceipt,
            observedRace,
            observedChild,
            LastOutcome.Action,
            LastOutcome.Reason,
            state.LastGate,
            diagnosticIdentity,
            configuration?.Id ?? 0,
            out long previous,
            out double windowUntil,
            out bool exhausted))
        {
            return;
        }
        SqueakLog.TryKernelResponse(() =>
        {
            var data = CaptureResponseLog();
            data.Details = FormatCompactDetails();
            data.RateSuppressed = previous;
            data.RateWindowUntil = windowUntil;
            return data;
        }, exhausted);
    }

    private UsDecision DescribeDecision()
    {
        var kind = Instance switch
        {
            Pawn => "Pawn",
            WorldObject => "WorldObject",
            _ => "Thing"
        };
        string action = string.IsNullOrEmpty(LastOutcome.Action) ? requestedAction : LastOutcome.Action;
        effectiveActions.TryGetValue(action, out var effective);
        string Source(string field) => effective != null && effective.Origins.TryGetValue(field, out var source) ? source : "";
        var tuning = effective?.Captured;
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
        return new(EvaluationOrder, observedInteraction?.OperationId, kind, observedRace, observedChild,
            lastObservation, action, LastOutcome.Reason,
            LastOutcome.Receipt?.Result.ToString() ?? "NotRequested", LastOutcome.Receipt?.Reason ?? "",
            lastRequest?.Audio.SourceDomain.ToString() ?? "", lastRequest?.Audio.SourceTier?.ToString() ?? "",
            lastRequest?.Audio.PackKey ?? "", lastRequest?.Audio.EntryKey ?? "",
            lastRequest?.Audio.AudioId ?? "", Source(observedInteraction.HasValue
                ? "interactionIntervalSeconds" : "simulationIntervalTicks"), Source("volume"), seconds, ticks)
        {
            Gate = LastOutcome.Reason == "HardDeadline" ? state.LastGate : null,
            SourceTiming = tuning is { HasSourceTiming: true } ? new UsSourceTiming(tuning.Chance, Source("chance"),
                tuning.CheckSharedCooldown, Source("checkSharedCooldown"),
                tuning.WriteSharedCooldown, Source("writeSharedCooldown")) : null
        };
    }

    internal UsObservedInstance Describe()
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

    internal static string ObservedInstances(RuntimeDomain domain, string query)
        => UsWire.Write(ReadHistory(domain, query));

    private static UsHistory ReadHistory(RuntimeDomain domain, string query)
    {
        const int limit = 100;
        var rows = new List<UsObservedInstance>();
        if (!GameRuntime.IsOwnerThread || resetting || !InCurrentGame) return new(rows, false);
        query = query?.Trim() ?? "";
        var observed = sessions.Values.Where(s => ReferenceEquals(s.Runtime, domain) && s.HasEvaluation);
        // The full displayed ID still finds an older Pawn/1 among many newer Pawn/1… rows.
        var ordered = query.Length == 0 ? observed.OrderByDescending(s => s.EvaluationOrder)
            : observed.OrderByDescending(s => s.InstanceId.Equals(query, StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(s => s.EvaluationOrder);
        foreach (var session in ordered)
        {
            var row = session.Describe();
            if (query.Length != 0 && !Matches(row)) continue;
            if (rows.Count == limit) return new(rows, true);
            rows.Add(row);
        }
        return new(rows, false);

        // Use the values themselves. A record's generated text includes member names
        // such as DefName, which used to make a search for "Name" match every row.
        bool Has(string? value) => value?.Contains(query, StringComparison.OrdinalIgnoreCase) == true;
        bool Matches(UsObservedInstance row) => Has(row.Label) || Has(row.Id)
            || Recorded(row.Latest) || row.LastEvent is { } previous
                && previous.EvaluationOrder != row.Latest.EvaluationOrder && Recorded(previous);
        bool Recorded(UsDecision d) => Has(d.Action) || Has(d.Target) || Has(d.Child)
            || Has(d.SourceDomain) || Has(d.Tier) || Has(d.Pack) || Has(d.Entry) || Has(d.Sound)
            || Has(d.Reason) || Has(d.Gate) || Has(d.Result) || Has(d.ReceiptReason)
            || d.SourceTiming is { } timing && (Has(timing.ChanceSource) || Has(timing.CheckSource) || Has(timing.WriteSource))
            || Has(d.IntervalSource) || Has(d.VolumeSource) || Has(d.Tick.ToString())
            || Has(d.Ticks?.ToString()) || Has(d.Seconds?.ToString());
    }
}
