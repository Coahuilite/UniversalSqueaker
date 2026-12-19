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
            _ => T("US.Panel.Route." + state.Output.Mode)
        };
    }

    internal static string Recorded(SettingsDecision d, bool isEvent) =>
        T(isEvent ? "US.Panel.LastEvent" : "US.Panel.LastState") + " · tick " + d.Tick;

    internal static string Address(SettingsDecision d) =>
        T("US.Panel.Kind." + d.Target.Kind) + " · " + FieldText.Id(d.Target) + " · " + d.Action;

    // Read the current configuration of exactly the recorded target and action. A
    // broader supplying pack never redirects a child to the race's tuning page.
    internal static string Tuning(SettingsDecision d, SettingsSnapshot state, IUsSettingsQueries queries)
    {
        if (state.PublicationPending) return T("US.Trace.Pending");
        if (!state.Readable) return T("US.Trace.Unavailable");
        var action = queries.InspectAction(d);
        if (action == null) return T("US.Trace.Unavailable");
        var lines = new List<string>
        {
            T(d.Target.Kind != SettingsKind.Pawn ? "US.Trace.Objects"
                : d.Target.Child == "" ? "US.Trace.Race" : "US.Trace.Child")
        };
        if (action.Status != "") lines.Add(action.Status);
        foreach (var field in action.Fields)
        {
            string text = FieldText.Label(field.Key) + " · " + FieldText.TraceReading(field);
            if (field.Source != "") text += " · " + FieldText.Source(field.Source);
            if (field.InheritedActions.Count > 0) text += " · " + string.Join(" → ", field.InheritedActions);
            lines.Add(text);
        }
        return string.Join("\n", lines);
    }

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
        if (d.Assignment is { } choice)
            lines.Add(T("US.Session.Recorded") + " · " + T(d.ByName ? "US.Session.ByName" : "US.Session.Individual")
                + " · " + (choice.Key == "" ? T("US.Session.NoPacks") : choice.Key));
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
        return string.Join("\n", lines);
    }
}
