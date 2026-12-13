using System.Collections.Generic;
using System.Linq;
using Verse;

namespace UniversalSqueaker.UI;

// Format a recorded result. Opening either view must never replay a decision.
internal static class DecisionText
{
    private static string T(string key) => key.Translate();
    internal static string Summary(SettingsDecision d)
    {
        string result = T("US.Diagnostics.Capture.State." + d.Result);
        return (d.Action.Length == 0 ? "" : d.Action + "   ·   ") + result;
    }

    internal static string Reason(SettingsDecision d) => d.Reason switch
    {
        "InteractionDeadline" or "HardDeadline" => T("US.Panel.Reason.Cooldown"),
        "NoBoundAudio" => T("US.Panel.Reason.NoAudio"),
        "NoTrueAction" => T("US.Panel.Reason.NoAction"),
        "Ineligible" => T("US.Panel.Reason.Ineligible"),
        "ActionOrScopeRejected" => T("US.Panel.Reason.Scope"),
        "ChanceRejected" or "TalkingRejected" => T("US.Panel.Reason.Chance"),
        "NoVocalOrgans" => T("US.Panel.Reason.Vocal"),
        "TickOccupied" => T("US.Panel.Reason.Busy"),
        _ => ""
    };

    internal static string Detail(SettingsDecision d)
    {
        string reason = Reason(d);
        var lines = new List<string> { Summary(d), $"{FieldText.Id(d.Target)}   ·   tick {d.Tick}" };
        if (reason.Length != 0) lines.Add(reason);
        string codes = string.Join(" · ", new[] { d.Reason, d.ReceiptReason }.Where(x => x != "").Distinct());
        if (codes.Length != 0) lines.Add(codes);
        if (d.Seconds is > 0 || d.Ticks is > 0)
            lines.Add(T("US.Panel.Remaining") + "   " + (d.Seconds.HasValue ? $"{d.Seconds:0.###} s" : $"{d.Ticks} ticks"));
        if (d.Sound.Length != 0)
        {
            lines.Add("");
            lines.Add(string.Join("   ·   ", new[] { d.Tier, d.Pack }.Where(x => x.Length != 0)));
            lines.Add(d.Sound);
        }
        if (d.IntervalSource != "" || d.VolumeSource != "") lines.Add("");
        if (d.IntervalSource != "") lines.Add(T("US.Diagnostics.Gate.ActionCooldown") + "   ·   " + FieldText.Source(d.IntervalSource));
        if (d.VolumeSource != "") lines.Add(T("US.Tuning.Factor.Volume") + "   ·   " + FieldText.Source(d.VolumeSource));
        return string.Join("\n", lines);
    }
}
