using System;
using UniversalSqueaker.UI;
using UnityEngine;
using Verse;

namespace UniversalSqueaker;

internal sealed partial class NativeSettingsPage
{
    private static readonly SettingsMode[] modes =
        { SettingsMode.Fallback, SettingsMode.Remix, SettingsMode.Vanilla, SettingsMode.Disabled };
    private bool editingEnd;
    private bool showFallbackTable;
    private sealed record Confirmation(string Title, string Text, string Accept, SettingsCommand Command, bool Review = false)
    {
        internal readonly ScrollList Message = new();
    }
    private Confirmation? confirmation;

    // Only the three global controls use native inline entry. Advanced edits
    // handed off by the provider retain their own exact address in Recover.
    private void Numeric(Rect rect, SettingsCommand original, string label, bool end = false)
    {
        var editor = owner.Numbers;
        bool active = editor.Draft?.Original.GetType() == original.GetType() && editingEnd == end;
        string text = active ? NumberEditor.FieldTextOf(editor.Draft!, end) :
            original is SetDistanceRange range ? FieldText.Value(end ? range.End : range.Start) :
            NumberEditor.Initial(original);
        var ev = Event.current;
        if (active && ev.type == EventType.MouseDown && !rect.Contains(ev.mousePosition)
            && string.IsNullOrEmpty(Input.compositionString))
        {
            if (owner.ResolveDraft()) GUI.FocusControl(null);
            else ev.Use();
        }
        string next = Widgets.TextField(rect, text);
        TooltipHandler.TipRegion(rect, original is SetDistanceRange ? T("US.Ice.RangeLimits") : NumberEditor.Help(original));
        if (next == text) return;
        if (!active || editor.Draft == null)
        {
            if (!owner.ResolveDraft()) return;
            if (original is SetDistanceRange && owner.Session?.Read().Output is { } current)
                original = new SetDistanceRange(current.Start, current.End);
            editor.Begin(original, label);
            editingEnd = end;
        }
        editor.Write(editor.WithField(next, end));
    }

    private SettingsCommand? Volume(Rect rect, SettingsSnapshot state)
    {
        float volume = state.Output.Volume;
        string label = T("US.Basic.Volume");
        float w = Text.CalcSize(label).x + 14f;
        CenterLabel(new Rect(rect.x, rect.y, w, rect.height), label, Muted);
        // Verse identifies a drag by the slider rectangle. Reserve the full percentage width.
        const float readout = 100f;
        var value = new Rect(rect.xMax - readout, rect.y, readout, rect.height);
        if (!state.Readable) { CenterLabel(value, FieldText.VolumeLabel(volume)); return null; }
        Numeric(new Rect(value.x + 4f, rect.center.y - 16f, 74f, 32f), new SetVolume(volume), label);
        CenterLabel(new Rect(value.xMax - 20f, rect.y, 20f, rect.height), "%", Gold);
        if (owner.Numbers.Draft?.Original is SetVolume) return null;
        // The Verse slider changes only on a drag. Keep a click path for small adjustments.
        double percent = volume * 100d;
        if (Option(new Rect(rect.x + w, rect.center.y - 14f, 28f, 28f), "−") && volume > 0f)
            return new SetVolume(FieldText.VolumeFactor(percent - 10));
        if (Option(new Rect(value.x - 28f, rect.center.y - 14f, 28f, 28f), "+") && volume < 1f)
            return new SetVolume(FieldText.VolumeFactor(percent + 10));
        var slider = new Rect(rect.x + w + 36f, rect.center.y - 6f, rect.width - readout - w - 72f, 20f);
        float next = Widgets.HorizontalSlider(slider, volume, 0f, 1f);
        return next.Equals(volume) ? null : new SetVolume(FieldText.VolumeFactor(next * 100d));
    }

    private SettingsCommand? Playback(Rect area, SettingsSnapshot state)
    {
        var output = state.Output;
        SettingsCommand? edit = null;
        using var list = Details.Begin(area);
        list.Section(T("US.UI.Output"));
        foreach (var mode in modes)
        {
            bool active = output.Mode == mode;
            string help = T("US.Panel.Route." + mode);
            bool fallback = active && mode == SettingsMode.Fallback;
            string disclosure = fallback ? T(output.UseFallbackTable ? "US.Panel.TableOn" : "US.Panel.TableOff")
                + " · " + T(showFallbackTable ? "US.Panel.Less" : "US.Panel.More") : "";
            float buttonWidth = fallback ? Text.CalcSize(disclosure).x + 24f : 0f;
            float helpWidth = list.Width - 174f - (fallback ? buttonWidth + 12f : 0f);
            var row = list.Take(Math.Max(40f, Text.CalcHeight(help, helpWidth) + 10f));
            if (active) Widgets.DrawBoxSolid(row, Chosen);
            var radio = new Rect(8f, row.y, 140f, row.height);
            if (!active && state.Readable) Widgets.DrawHighlightIfMouseover(radio);
            CenterLabel(new Rect(166f, row.y, helpWidth, row.height), help, active ? Color.white : Muted);
            bool picked = Widgets.RadioButtonLabeled(radio, FieldText.Value(mode), active, !state.Readable);
            if (fallback && Option(new Rect(row.xMax - buttonWidth - 8f, row.center.y - 16f, buttonWidth, 32f), disclosure))
                showFallbackTable = !showFallbackTable;
            if (fallback && showFallbackTable)
            {
                var option = list.Take(36f);
                option.xMin += 24f;
                Toggle(option, SettingsSwitch.UseFallbackTable, "US.Panel.UseFallbackTable", output.UseFallbackTable);
                list.Label(T("US.Panel.UseFallbackTableHint"), Muted, 58f);
                list.Label(T("US.Panel.FallbackAnimals"), Muted, 58f);
                list.Take(6f);
            }
            if (!picked || !state.Readable || active) continue;
            if (mode == SettingsMode.Remix)
                confirmation = new(T("US.Remix.Confirm.Title"), T("US.Panel.ReviewRemix"),
                    T("US.Remix.Confirm.Continue"), new SetMode(mode), Review: true);
            else edit = new SetMode(mode);
        }

        list.Take(12f);
        var activity = list.Take(40f);
        string frequency = T("US.Native.Frequency");
        CenterLabel(new Rect(0f, activity.y, activity.width - 446f, activity.height), frequency, Gold);
        var custom = new Rect(activity.xMax - 434f, activity.y + 4f, 152f, 32f);
        if (state.Readable) Numeric(custom, new SetActivity(output.Activity), frequency);
        else CenterLabel(custom, FieldText.Value(output.Activity));
        CenterLabel(new Rect(custom.xMax + 4f, activity.y, 24f, 40f), "×");
        if (state.Readable && output.Activity is >= .1 and <= 3 && owner.Numbers.Draft?.Original is not SetActivity)
        {
            var track = new Rect(activity.xMax - 246f, activity.y + 10f, 246f, 20f);
            float rate = (float)output.Activity;
            float moved = Widgets.HorizontalSlider(track, rate, .1f, 3f);
            if (moved != rate) edit = new SetActivity((double)(decimal)moved);
        }
        list.Label(T("US.Native.FrequencyNote"), Muted);
        Toggle(list.Take(36f), SettingsSwitch.Talking, "US.Tuning.ScaleTalking", output.Talking);
        Toggle(list.Take(36f), SettingsSwitch.EasterEggs, "US.Tuning.EasterEggs", output.EasterEggs);

        if (state.Readable)
        {
            list.Section(T("US.Ice.Distance") + " · " + FieldText.Value(output.Distance));
            var presets = list.Take(42f);
            foreach (var preset in new[] { SettingsDistance.Conservative, SettingsDistance.Balanced, SettingsDistance.Strong })
            {
                float width = presets.width / 3f;
                if (Option(new Rect((int)preset * width, presets.y, width, 34f),
                    FieldText.Value(preset), preset == output.Distance) && preset != output.Distance)
                    edit = new SetDistancePreset(preset);
            }
            var pair = new SetDistanceRange(output.Start, output.End);
            void Endpoint(string key, bool end)
            {
                var row = list.Take(40f);
                string title = T(key);
                CenterLabel(new Rect(0f, row.y, row.width - 170f, 40f), title);
                Numeric(new Rect(row.xMax - 160f, row.y + 4f, 160f, 32f), pair, title, end);
            }
            Endpoint("US.Ice.FadeStart", false);
            Endpoint("US.Ice.FadeEnd", true);
            list.Label(T("US.Ice.RangeLimits"), Muted);
            var log = list.Take(44f);
            CenterLabel(new Rect(0f, log.y, log.width - 322f, 44f), T("US.Diagnostics.Logging.Label"));
            foreach (var level in Enum.GetValues<SettingsLogging>())
                if (Option(Choice(log, (int)level), FieldText.Value(level), output.Logging == level))
                    edit = new SetLogging(level);
        }

        list.Take(10f);
        list.Section(T("US.Panel.Entries"));
        float half = (list.Width - 12f) / 2f;
        var shortcuts = list.Take(36f);
        void Toggle(Rect rect, SettingsSwitch key, string label, bool current)
        {
            bool value = Check(rect, T(label), current, state.Readable);
            if (value != current) edit = new SetSwitch(key, value);
        }
        Toggle(new Rect(0f, shortcuts.y, half, shortcuts.height), SettingsSwitch.MainMenu, "US.UI.MainMenuEntry", output.MainMenu);
        Toggle(new Rect(half + 12f, shortcuts.y, half, shortcuts.height), SettingsSwitch.Options, "US.UI.OptionsEntry", output.Options);
        list.Label(T("US.Panel.EntryNote"), Muted);

        if (state.Readable)
        {
            list.Take(10f);
            list.Section(T("US.UI.Nav.Restore"));
            var row = list.Take(40f);
            Restore(new Rect(0f, row.y + 3f, half, 34f), SettingsReset.Distance);
            Restore(new Rect(half + 12f, row.y + 3f, half, 34f), SettingsReset.Basics);
        }
        return edit;

        void Restore(Rect rect, SettingsReset area)
        {
            string title = T("US.Panel.Reset." + area);
            if (Option(rect, title))
                confirmation = new(title, T("US.Reset.Area." + area + ".Confirm"),
                    T("US.Reset.Confirm"), new ResetSettings(area));
        }
    }

    // Confirmation is local to this editor. Escape, closing the window or changing the
    // ability to write cannot leave a delayed command targeting a replacement session.
    private SettingsCommand? Confirm(Rect area, bool writable)
    {
        var prompt = confirmation!;
        float width = Math.Min(570f, area.width - 48f);
        float titleHeight;
        using (new TextBlock(GameFont.Medium)) titleHeight = Text.CalcHeight(prompt.Title, width);
        // Long pack keys and source IDs must not push the choice below the window.
        const float controls = 24f + 38f;
        float available = Math.Max(1f, area.height - 48f - controls);
        float message = Math.Min(available, titleHeight + 14f + Text.CalcHeight(prompt.Text, width));
        float height = message + controls;
        float x = area.center.x - width / 2f;
        float y = Math.Max(area.y + 24f, area.center.y - height / 2f);
        Widgets.DrawMenuSection(new Rect(x - 24f, y - 24f, width + 48f, height + 48f));
        using (var list = prompt.Message.Begin(new Rect(x, y, width, message)))
        {
            using (new TextBlock(GameFont.Medium, TextAnchor.MiddleLeft, Gold))
                Widgets.Label(list.Take(Text.CalcHeight(prompt.Title, list.Width)), prompt.Title);
            list.Take(14f);
            Widgets.Label(list.Take(Text.CalcHeight(prompt.Text, list.Width)), prompt.Text);
        }
        var buttons = new Rect(x, y + height - 38f, width, 38f);
        var cancel = new Rect(x, buttons.y, Math.Min(140f, width * .38f), buttons.height);
        float acceptWidth = Math.Min(220f, width - cancel.width - 12f);
        var accept = new Rect(buttons.xMax - acceptWidth, buttons.y, acceptWidth, buttons.height);
        bool removing = prompt.Command is RemoveMissingPack or ForgetUnloadedAssignment or ResetSettings or SetSource;
        if (removing ? Widgets.ButtonText(cancel, T("US.Common.Cancel")) : Option(cancel, T("US.Common.Cancel")))
            confirmation = null;
        else if (writable && (removing ? Option(accept, prompt.Accept) : Widgets.ButtonText(accept, prompt.Accept)))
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
