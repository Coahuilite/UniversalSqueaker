using System;
using System.Linq;
using UniversalSqueaker.Sdk;
using Verse;

namespace UniversalSqueaker;

internal sealed partial class SettingsSession
{
    public SettingsInstances Instances(string query)
    {
        var payload = OfficialProduct.Instance?.Client.Observe(query);
        if (string.IsNullOrEmpty(payload))
            return new(Array.Empty<SettingsInstance>(), false, "US.Basic.Unavailable".Translate());
        var history = UsWire.Read<UsHistory>(payload);
        return new(Array.AsReadOnly(history.Items.Select(ProjectInstance).ToArray()), history.Truncated);
    }

    private static SettingsInstance ProjectInstance(UsObservedInstance row)
    {
        var latest = ProjectDecision(row.Latest);
        var previous = row.LastEvent == null ? null
            : row.LastEvent.EvaluationOrder == row.Latest.EvaluationOrder ? latest : ProjectDecision(row.LastEvent);
        return new(row.Id, row.Label, latest, previous);
    }

    private static SettingsDecision ProjectDecision(UsDecision decision)
    {
        var target = new SettingsTarget(Enum.Parse<SettingsKind>(decision.Family), decision.Target, decision.Child);
        var timing = decision.SourceTiming;
        return new(target, decision.Tick, decision.Action, decision.Reason, decision.Result, decision.ReceiptReason,
            decision.SourceDomain, decision.Tier, decision.Pack, decision.Entry, decision.Sound, decision.IntervalSource,
            decision.VolumeSource, decision.Seconds, decision.Ticks)
        {
            EvaluationOrder = decision.EvaluationOrder,
            OperationId = decision.OperationId,
            Gate = decision.Gate ?? "",
            Chance = timing?.Chance is { } chance ? (chance, timing.ChanceSource) : null,
            CheckSharedCooldown = timing?.CheckSharedCooldown is { } check ? (check, timing.CheckSource) : null,
            WriteSharedCooldown = timing?.WriteSharedCooldown is { } write ? (write, timing.WriteSource) : null
        };
    }
}
