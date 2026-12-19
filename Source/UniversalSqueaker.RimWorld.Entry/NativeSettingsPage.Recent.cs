using System;
using System.Linq;
using UniversalSqueaker.UI;
using UnityEngine;
using Verse;

namespace UniversalSqueaker;

internal sealed partial class NativeSettingsPage
{
    private sealed record Observation(SettingsDecision Decision, string Heading, string Reason, string Context,
        SettingsPawn? Pawn, SettingsDecision? LatestState);
    private Observation[]? observations;
    private System.Collections.Generic.IReadOnlyList<NamedVoice> names = Array.Empty<NamedVoice>();
    private Observation? expanded;
    private SettingsDecision? inspecting;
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
        return new(last, title, reason, context, instance.Pawn, last != instance.Latest ? instance.Latest : null);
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
        inspecting = null;
        showLastState = false;
        Details.Reset();
    }

    private SettingsCommand? Recent(Rect area, SettingsSnapshot state, IUsSettingsQueries queries)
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
            names = snapshot.Names;
            observations = snapshot.Items.Select(Describe).ToArray();
            if (expanded?.Pawn is { } previous)
                expanded = observations.FirstOrDefault(o => o.Pawn?.Session == previous.Session);
        }
        bool empty = observations.Length == 0 && names.Count == 0;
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
            return null;
        }

        using var list = Details.Begin(area);
        if (limited) list.Label(T("US.Panel.Limited") + " · " + T("US.Native.RecentSearch"), Gold);
        list.Label(T("US.Native.Checks"), Muted);
        if (names.Count > 0)
        {
            list.Section(T("US.Session.Names"));
            foreach (var choice in names)
            {
                string label = choice.Name + " · " + FieldText.Id(choice.Target) + "\n" + SessionChoices.Describe(state, choice.Voice);
                var line = list.Take(Math.Max(42f, Text.CalcHeight(label, list.Width - 130f) + 6f));
                if (!list.Visible(line)) continue;
                CenterLabel(new Rect(0f, line.y, list.Width - 130f, line.height), label);
                if (state.Readable && Option(new Rect(line.xMax - 118f, line.center.y - 16f, 110f, 32f), T("US.Panel.Remove")))
                {
                    observations = null;
                    return new ClearNamedVoice(choice);
                }
            }
        }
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
                    inspecting = null;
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
                    return null;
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
                    inspecting = null;
                    showLastState = false;
                }
                if (Option(new Rect(half + 6f, tabs.y, half, tabs.height), DecisionText.Recorded(latest, false), showLastState))
                {
                    inspecting = null;
                    showLastState = true;
                }
                list.Take(6f);
                if (showLastState) decision = latest;
            }
            list.Label(DecisionText.Detail(decision), Muted);
            if (decision.Action != "" && decision.Target.DefName != "")
            {
                bool showing = inspecting == decision;
                if (Option(list.Take(34f), T(showing ? "US.Trace.Hide" : "US.Trace.Tuning")))
                    inspecting = showing ? null : decision;
                list.Take(6f);
                if (inspecting == decision)
                {
                    list.Label(DecisionText.Address(decision), Gold);
                    list.Label(DecisionText.Tuning(decision, state, queries));
                }
            }
            if (item.Pawn is { } pawn && VoiceChoices(list, state, pawn) is { } edit)
            {
                observations = null;
                return edit;
            }
        }
        return null;
    }

    private static SettingsCommand? VoiceChoices(ScrollList list, SettingsSnapshot state, SettingsPawn pawn)
    {
        var options = SessionChoices.For(state, pawn).ToArray();
        if (options.Length == 0) return null;
        list.Label(T("US.Session.Title") + " · " + SessionChoices.Scope(pawn), Gold);
        list.Label(SessionChoices.Current(state, pawn), Muted);
        if (!state.Readable) return null;
        foreach (var option in options)
        {
            float width = list.Width - (pawn.Name == "" ? 142f : 276f);
            string title = option.Label + "\n" + option.Detail;
            var row = list.Take(Math.Max(44f, Text.CalcHeight(title, width) + 10f));
            if (!list.Visible(row)) continue;
            CenterLabel(new Rect(0f, row.y, width, row.height), title);
            if (Option(new Rect(width + 8f, row.center.y - 16f, 128f, 32f), T("US.Session.Individual"), pawn.Individual == option.Voice))
                return new SetSessionVoice(pawn, false, option.Voice);
            if (pawn.Name != "" && Option(new Rect(width + 142f, row.center.y - 16f, 128f, 32f),
                    T("US.Session.ByName"), pawn.ByName == option.Voice))
                return new SetSessionVoice(pawn, true, option.Voice);
        }
        return null;
    }
}
