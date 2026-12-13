using System;
using UniversalSqueaker.UI;
using UnityEngine;
using Verse;

namespace UniversalSqueaker;

internal sealed partial class NativeSettingsPage
{
    private static readonly SettingsMode[] modes =
        { SettingsMode.Fallback, SettingsMode.Remix, SettingsMode.Vanilla, SettingsMode.Disabled };
    private static readonly double[] activityChoices = { .5, 1, 2 };
    private sealed record Confirmation(string Title, string Text, string Accept, SettingsCommand Command, bool Review = false);
    private Confirmation? confirmation;

    private static SettingsCommand? Volume(Rect rect, SettingsSnapshot state)
    {
        float volume = state.Output.Volume;
        string label = T("US.Basic.Volume") + "  " + volume.ToString("P0");
        // Verse identifies a drag by the slider rectangle. Keep it fixed across 9%, 10% and 100%.
        float w = Text.CalcSize(T("US.Basic.Volume") + "  100 %").x + 16f;
        CenterLabel(new Rect(rect.x, rect.y, w, rect.height), label);
        if (!state.Readable) return null;
        // The Verse slider changes only on a drag. Keep a click path for small adjustments.
        float percent = MathF.Round(volume * 100f);
        if (Widgets.ButtonText(new Rect(rect.x + w, rect.y + 4f, 30f, 28f), "−") && volume > 0f)
            return new SetVolume(Math.Max(0f, percent - 10f) / 100f);
        if (Widgets.ButtonText(new Rect(rect.xMax - 30f, rect.y + 4f, 30f, 28f), "+") && volume < 1f)
            return new SetVolume(Math.Min(100f, percent + 10f) / 100f);
        var slider = new Rect(rect.x + w + 38f, rect.center.y - 6f, rect.width - w - 76f, 20f);
        float next = Widgets.HorizontalSlider(slider, volume, 0f, 1f);
        return next.Equals(volume) ? null : new SetVolume(next);
    }

    private SettingsCommand? Playback(Rect area, SettingsSnapshot state)
    {
        var output = state.Output;
        SettingsCommand? edit = null;
        using var list = details.Begin(area);
        list.Label(T("US.UI.Output"));
        foreach (var mode in modes)
        {
            bool active = output.Mode == mode;
            string help = T("US.Panel.Route." + mode);
            var row = list.Take(Math.Max(40f, Text.CalcHeight(help, list.Width - 174f) + 10f));
            if (active) Widgets.DrawHighlightSelected(row);
            CenterLabel(new Rect(166f, row.y, row.width - 174f, row.height), help);
            if (!Widgets.RadioButtonLabeled(new Rect(8f, row.y, 140f, row.height),
                    FieldText.Value(mode), active, !state.Readable) || !state.Readable || active) continue;
            if (mode == SettingsMode.Remix)
                confirmation = new(T("US.Remix.Confirm.Title"), T("US.Panel.ReviewRemix"),
                    T("US.Remix.Confirm.Continue"), new SetMode(mode), Review: true);
            else edit = new SetMode(mode);
        }

        list.Take(14f);
        var activity = list.Take(42f);
        CenterLabel(new Rect(0f, activity.y, activity.width - 252f, activity.height),
            T("US.Native.Frequency") + "  ·  " + FieldText.Value(output.Activity) + "×");
        for (int i = 0; i < activityChoices.Length && state.Readable; i++)
        {
            double value = activityChoices[i];
            var rect = new Rect(activity.xMax - 248f + i * 82f, activity.y + 6f, 74f, 30f);
            if (Tab(rect, FieldText.Value(value) + "×", value == output.Activity)) edit = new SetActivity(value);
        }
        list.Label(T("US.Native.FrequencyNote"));

        list.Take(10f);
        list.Label(T("US.Panel.Entries"));
        void Shortcut(SettingsSwitch key, string label, bool current)
        {
            bool value = current;
            Widgets.CheckboxLabeled(list.Take(34f), T(label), ref value, disabled: !state.Readable);
            if (value != current) edit = new SetSwitch(key, value);
        }
        Shortcut(SettingsSwitch.MainMenu, "US.UI.MainMenuEntry", output.MainMenu);
        Shortcut(SettingsSwitch.Options, "US.UI.OptionsEntry", output.Options);
        list.Label(T("US.Panel.EntryNote"));

        if (state.Readable)
        {
            list.Take(12f);
            list.Label(T("US.UI.Nav.Restore"));
            Restore(SettingsReset.Distance);
            Restore(SettingsReset.Basics);
        }
        return edit;

        void Restore(SettingsReset area)
        {
            var row = list.Take(42f);
            string title = T("US.Panel.Reset." + area);
            CenterLabel(new Rect(0f, row.y, row.width - 140f, row.height), title);
            if (Widgets.ButtonText(new Rect(row.xMax - 128f, row.y + 4f, 128f, 34f), T("US.Reset.Confirm")))
                confirmation = new(title, T("US.Reset.Area." + area + ".Confirm"),
                    T("US.Reset.Confirm"), new ResetSettings(area));
        }
    }

    // Confirmation is local to this editor. Escape, closing the window or changing the
    // ability to write cannot leave a delayed command targeting a replacement session.
    private SettingsCommand? Confirm(Rect area, bool writable)
    {
        var prompt = confirmation!;
        Note(ref area, prompt.Title);
        Note(ref area, prompt.Text);
        area.yMin += 16f;
        if (Widgets.ButtonText(new Rect(0f, area.y, 140f, 38f), T("US.Common.Cancel")))
            confirmation = null;
        else if (writable && Widgets.ButtonText(new Rect(area.width - 250f, area.y, 250f, 38f), prompt.Accept))
        {
            if (prompt.Review)
                confirmation = new(prompt.Title, T("US.Remix.Confirm2.Body"), T("US.Remix.Confirm.Enable"), prompt.Command);
            else
            {
                confirmation = null;
                return prompt.Command;
            }
        }
        return null;
    }
}
