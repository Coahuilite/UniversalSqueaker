using System;
using System.Linq;
using UniversalSqueaker.UI;
using UnityEngine;
using Verse;

namespace UniversalSqueaker;

internal sealed partial class NativeSettingsPage
{
    private sealed record Observation(SettingsDecision Decision, string Heading, string Reason, string Context);
    private Observation[]? observations;
    private Observation? expanded;
    private bool limited;

    private static Observation Describe(SettingsInstance instance)
    {
        var last = instance.LastEvent ?? instance.Latest;
        string action = last.Action;
        const string prefix = "us.core/";
        if (action.StartsWith(prefix, StringComparison.Ordinal)
            && ("US.Action." + action[prefix.Length..]).TryTranslate(out var label))
            action = label;
        string title = instance.Label + (action == "" ? "" : "  ·  " + action)
            + "  ·  " + T("US.Diagnostics.Capture.State." + last.Result);
        string reason = DecisionText.Reason(last);
        string context = T(instance.LastEvent == null ? "US.Panel.LastState" : "US.Panel.LastEvent") + "  ·  " + instance.Id;
        if (last.Target.Child != "") context += "  ·  " + FieldText.Id(last.Target);
        return new(last, title, reason, context);
    }

    private void Recent(Rect area, SettingsSnapshot state, IUsSettingsQueries queries)
    {
        string route = T("US.Panel.Route." + state.Output.Mode);
        if (state.Output.Volume == 0f) route = T("US.Native.Muted") + "  " + route;
        if (Option(new Rect(area.width - 118f, area.y, 118f, 34f), T("US.UI.Refresh")))
        {
            observations = null;
            expanded = null;
            details.Reset();
        }
        if (observations == null)
        {
            var snapshot = queries.Instances("");
            limited = snapshot.Truncated;
            observations = snapshot.Items.Select(Describe).ToArray();
        }
        string title = T("US.Native.Recent") + (limited ? " · " + T("US.Panel.Limited") : "");
        CenterLabel(new Rect(0f, area.y, area.width - 130f, 34f), title, Gold);
        area.yMin += 42f;
        Note(ref area, route, state.Output.Volume == 0f ? Gold : Color.white);
        if (observations.Length == 0)
        {
            Empty(area, T("US.Native.NoEventsTitle"), T("US.Native.NoEvents"), Microphone.Value);
            return;
        }

        using var list = details.Begin(area);
        list.Label(T("US.Native.Checks"), Muted);
        list.Take(6f);
        foreach (var item in observations)
        {
            float w = list.Width - 268f;
            float h = Text.CalcHeight(item.Heading, w);
            float why = item.Reason == "" ? 0f : Text.CalcHeight(item.Reason, w) + 2f;
            float context = Text.CalcHeight(item.Context, w);
            var row = list.Take(h + why + context + 22f);
            bool open = ReferenceEquals(item, expanded);
            if (list.Visible(row))
            {
                Widgets.DrawBoxSolid(row, open ? Chosen : Recess);
                CenterLabel(new Rect(12f, row.y + 10f, w, h), item.Heading, Gold);
                if (why > 0f) Widgets.Label(new Rect(12f, row.y + 12f + h, w, why), item.Reason);
                Secondary(new Rect(12f, row.y + 12f + h + why, w, context), item.Context);
                float y = row.center.y - 16f;
                if (Option(new Rect(row.xMax - 239f, y, 110f, 32f),
                        T(open ? "US.Native.Hide" : "US.Panel.Details")))
                    expanded = open ? null : item;
                var at = item.Decision.Target;
                if (at.DefName != "" && Widgets.ButtonText(new Rect(row.xMax - 121f, y, 113f, 32f), T("US.Native.FindPacks")))
                {
                    // A child-only query would hide the parent race's packs. The root name
                    // matches both levels; the player still chooses the exact target and pack.
                    Navigate(Page.Packs);
                    search.filter.Text = at.DefName;
                    Filter(new Assignments.Filter(search.filter.Text));
                    return;
                }
            }
            list.Take(5f);
            if (ReferenceEquals(item, expanded)) list.Label(DecisionText.Detail(item.Decision), Muted);
        }
    }
}
