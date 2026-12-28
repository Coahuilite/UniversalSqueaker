using System.Collections.Generic;
using System.Linq;
using Verse;

namespace UniversalSqueaker.UI;

// Keep current settings separate from history. Opening either view never replays a decision.
internal static class DecisionText
{
    private static string T(string key) => key.Translate();
    internal static string Current(SettingsSnapshot state)
    {
        if (state.PublicationPending) return T("US.Panel.Now.Pending");
        if (!state.Readable) return T("US.Panel.Now.ReadOnly");
        return state.Output.Status switch
        {
            { Off: true, Muted: true } => T("US.Panel.Now.OffMuted"),
            { Off: true } => T("US.Panel.Now.Off"),
            { Muted: true } => T("US.Panel.Now.Muted"),
            _ => T("US.Panel.Route.Enabled")
        };
    }

    internal static string Recorded(SettingsDecision d, bool isEvent) =>
        T(isEvent ? "US.Panel.LastEvent" : "US.Panel.LastState") + " · tick " + d.Tick;

    internal static string Summary(SettingsDecision d)
    {
        string result = T("US.Diagnostics.Capture.State." + d.Result);
        return (d.Action.Length == 0 ? "" : d.Action + "   ·   ") + result;
    }

    internal static string Reason(SettingsDecision d) => d.Reason switch
    {
        "InteractionDeadline" => T("US.Panel.Reason.InteractionCooldown"),
        "HardDeadline" when d.Gate == "OwnGameTickInterval" => T("US.Panel.Reason.OwnCooldown"),
        "HardDeadline" when d.Gate == "SharedGameTickInterval" => T("US.Panel.Reason.SharedCooldown"),
        "HardDeadline" => T("US.Panel.Reason.Cooldown"),
        "NoBoundAudio" => T("US.Panel.Reason.NoAudio"),
        "NoTrueAction" => T("US.Panel.Reason.NoAction"),
        "Ineligible" => T("US.Panel.Reason.Ineligible"),
        "ActionOrScopeRejected" => T("US.Panel.Reason.Scope"),
        "ChanceRejected" => T("US.Panel.Reason.Chance"),
        "TalkingRejected" => T("US.Panel.Reason.Talking"),
        "NoVocalOrgans" => T("US.Panel.Reason.Vocal"),
        "TickOccupied" => T("US.Panel.Reason.Busy"),
        _ => ""
    };

    internal static string Detail(SettingsDecision d)
    {
        string reason = Reason(d);
        var lines = new List<string> { Summary(d), $"{FieldText.Id(d.Target)}   ·   tick {d.Tick}" };
        if (reason.Length != 0) lines.Add(reason);
        string codes = string.Join(" · ", new[] { d.Reason, d.Gate, d.ReceiptReason }.Where(x => x != "").Distinct());
        if (codes.Length != 0) lines.Add(codes);
        if (d.Seconds is > 0 || d.Ticks is > 0)
            lines.Add(T("US.Panel.Remaining") + "   " + (d.Seconds.HasValue ? $"{d.Seconds:0.###} s" : $"{d.Ticks} ticks"));
        if (d.Sound.Length != 0)
        {
            lines.Add("");
            lines.Add(string.Join("   ·   ", new[] { T("US.Panel.SuppliedBy"), d.SourceDomain, d.Tier, d.Pack }
                .Where(x => x.Length != 0)));
            if (d.Entry.Length != 0) lines.Add(T("US.Panel.SoundEntry") + "   ·   " + d.Entry);
            lines.Add(d.Sound);
        }
        if (d.IntervalSource != "" || d.VolumeSource != "") lines.Add("");
        if (d.IntervalSource != "") lines.Add(T("US.Diagnostics.Gate.ActionCooldown") + "   ·   " + FieldText.Source(d.IntervalSource));
        if (d.VolumeSource != "") lines.Add(T("US.Tuning.Factor.Volume") + "   ·   " + FieldText.Source(d.VolumeSource));
        if (d.Chance is { } chance)
            lines.Add(T("US.Panel.BaseChance") + $"   {chance.Value:R}   ·   " + FieldText.Source(chance.Source));
        if (d.CheckSharedCooldown is { } check)
            lines.Add(T(check.Value ? "US.Panel.CheckShared" : "US.Panel.IgnoreShared") + "   ·   " + FieldText.Source(check.Source));
        if (d.WriteSharedCooldown is { } write)
            lines.Add(T(write.Value ? "US.Panel.WriteShared" : "US.Panel.SkipSharedWrite") + "   ·   " + FieldText.Source(write.Source));
        return string.Join("\n", lines);
    }
}
