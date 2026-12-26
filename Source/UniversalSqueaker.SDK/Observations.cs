using System.Collections.Generic;

namespace UniversalSqueaker.Sdk;

// Settlement values. Seconds and Ticks refer to the original decision, never the
// time a consumer opened the history. Evaluation order distinguishes same-tick events.
internal sealed record UsDecision(long EvaluationOrder, long? OperationId, string Family, string Target, string Child,
    long Tick, string Action, string Reason, string Result, string ReceiptReason, string SourceDomain,
    string Tier, string Pack, string Entry, string Sound, string IntervalSource, string VolumeSource,
    double? Seconds, long? Ticks);

internal sealed record UsObservedInstance(string Id, string Label, UsDecision Latest, UsDecision? LastEvent);
internal sealed record UsHistory(IReadOnlyList<UsObservedInstance> Items, bool Truncated);
