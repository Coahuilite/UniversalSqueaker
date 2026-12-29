using System.Collections.Generic;

namespace UniversalSqueaker.Sdk;

// Settlement values. Seconds and Ticks refer to the original decision, never the
// time a consumer opened the history. Evaluation order distinguishes same-tick events.
internal sealed record UsDecision(long EvaluationOrder, long? OperationId, string Family, string Target, string Child,
    long Tick, string Action, string Reason, string Result, string ReceiptReason, string SourceDomain,
    string Tier, string Pack, string Entry, string Sound, string IntervalSource, string VolumeSource,
    double? Seconds, long? Ticks)
{
    public string? Gate { get; init; }
    public UsSourceTiming? SourceTiming { get; init; }
}

// Only author values present at the time of the decision. Chance is the base
// probability before event/activity scaling, not a draw or an observed frequency.
internal sealed record UsSourceTiming(double? Chance, string ChanceSource,
    bool? CheckSharedCooldown, string CheckSource, bool? WriteSharedCooldown, string WriteSource);

internal sealed record UsObservedInstance(string Id, string Label, UsDecision Latest, UsDecision? LastEvent);
internal sealed record UsHistory(IReadOnlyList<UsObservedInstance> Items, bool Truncated);
