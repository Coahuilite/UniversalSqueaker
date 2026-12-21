using System;
using System.Linq;
using UniversalSqueaker.UI;
using UnityEngine;
using Verse;

namespace UniversalSqueaker;

internal sealed partial class NativeSettingsPage
{
    private sealed record Observation(SettingsDecision Decision, string Heading, string Reason, string Context,
        SettingsDecision? LatestState);
    private Observation[]? observations;
    private Observation? expanded;
    private bool showLastState;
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
        string context = DecisionText.Recorded(last, instance.LastEvent != null) + "  ·  " + instance.Id;
        if (last.Target.Child != "") context += "  ·  " + FieldText.Id(last.Target);
        return new(last, title, reason, context, last != instance.Latest ? instance.Latest : null);
    }

    private void ClearRecentSearch()
    {
        recentSearch.Reset();
        ResetRecent();
    }

    private void ResetRecent()
    {
        observations = null;
        expanded = null;
        showLastState = false;
        Details.Reset();
    }

    private void Recent(Rect area, SettingsSnapshot state, IUsSettingsQueries queries)
    {
        string previousQuery = recentSearch.filter.Text;
        float searchWidth = Math.Min(320f, area.width * .43f);
        var field = new Rect(area.width - 130f - searchWidth, area.y + 2f, searchWidth, 30f);
        SearchBox(recentSearch, field, "US.Native.RecentSearch");
        string query = recentSearch.filter.Text;
        if (Option(new Rect(area.width - 118f, area.y, 118f, 34f), T("US.UI.Refresh")) || query != previousQuery)
            ResetRecent();
        if (observations == null)
        {
            var snapshot = queries.Instances(query);
            limited = snapshot.Truncated;
            observations = snapshot.Items.Select(Describe).ToArray();
        }
        bool empty = observations.Length == 0;
        bool filtered = !string.IsNullOrWhiteSpace(query);
        recentSearch.noResultsMatched = filtered && empty;
        using (new TextBlock(TextAnchor.MiddleLeft, Gold))
            Widgets.LabelEllipses(new Rect(0f, area.y, field.x - 12f, 34f), T("US.Native.Recent"));
        area.yMin += 42f;
        Note(ref area, DecisionText.Current(state), state.Output.Status.Off || state.Output.Status.Muted
            || state.PublicationPending || !state.Readable ? Gold : Color.white);
        if (empty)
        {
            if (!filtered) Empty(area, T("US.Native.NoEventsTitle"), T("US.Native.NoEvents"), microphone);
            else if (Empty(area, T("US.Panel.NoRecords"), T("US.Native.RecentSearch"), TexButton.Search, T("US.UI.Clear")))
                ClearRecentSearch();
            return;
        }

        using var list = Details.Begin(area);
        if (limited) list.Label(T("US.Panel.Limited") + " · " + T("US.Native.RecentSearch"), Gold);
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
                {
                    expanded = open ? null : item;
                    showLastState = false;
                }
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
            if (!ReferenceEquals(item, expanded)) continue;
            var decision = item.Decision;
            if (item.LatestState is { } latest)
            {
                var tabs = list.Take(34f);
                float half = (tabs.width - 6f) / 2f;
                if (Option(new Rect(0f, tabs.y, half, tabs.height), DecisionText.Recorded(item.Decision, true), !showLastState))
                {
                    showLastState = false;
                }
                if (Option(new Rect(half + 6f, tabs.y, half, tabs.height), DecisionText.Recorded(latest, false), showLastState))
                {
                    showLastState = true;
                }
                list.Take(6f);
                if (showLastState) decision = latest;
            }
            list.Label(DecisionText.Detail(decision), Muted);
        }
    }
}
