using System.Globalization;

namespace UniversalSqueaker.UI.Icespar;

internal sealed partial class SettingsModel
{
    private bool moreOutput, showGlobal;
    private Action? Writable(Action action) => state.Readable ? action : null;

    private void Toggle(SettingsSwitch key, string label, bool current) =>
        items.Add(new(key.ToString(), T(label), state.Readable ? "" : On(current),
            On(current), Writable(() => Send(new SetSwitch(key, !current))), Selected: current));

    private void VolumeControls()
    {
        float volume = state.Output.Volume;
        captions[Caption.Level] = volume.ToString("P0");
        captions[Caption.Volume] = (state.Readable ? T("US.Basic.Volume") : captions[Caption.Level])
            + " · " + FieldText.Value(state.Output.Mode);
        flags[Flag.CanAdjust] = state.Readable;
        if (!state.Readable) return;

        // The meter reads the current setting, not the audio signal. The exact editor
        // and the two coarse steps use the same command and keep the current route.
        Button(Click.Level, captions[Caption.Level], () => Edit(T("US.Basic.Volume"), T("US.Panel.VolumeNote"),
            (volume * 100f).ToString("R", CultureInfo.InvariantCulture),
            s => Number(s, out double n) && n is >= 0 and <= 100 ? new SetVolume((float)(n / 100d)) : null,
            "US.Panel.VolumeNote"));
        float percent = MathF.Round(volume * 100f);
        actions[Click.Lower] = () => { if (volume > 0) Send(new SetVolume(Math.Max(0f, percent - 10f) / 100f)); };
        actions[Click.Raise] = () => { if (volume < 1) Send(new SetVolume(Math.Min(100f, percent + 10f) / 100f)); };
    }

    private void OutputPage()
    {
        Heading(T("US.UI.Output"), () => Navigate(Screen.Voices));
        var o = state.Output;
        items.Add(new("activity", T("US.Native.Frequency"), T("US.Panel.ActivityNote"), FieldText.Value(o.Activity) + "×",
            Writable(() => Edit(T("US.Native.Frequency"), T("US.Activity.Note"), FieldText.Value(o.Activity),
                s => Number(s, out double n) && n > 0 ? new SetActivity(n) : null, "US.Activity.Invalid"))));
        foreach (var mode in new[] { SettingsMode.Fallback, SettingsMode.Remix, SettingsMode.Vanilla, SettingsMode.Disabled })
        {
            if (o.Mode == mode)
            {
                items.Add(new("mode:" + mode, FieldText.Value(mode), T("US.Panel.Route." + mode),
                    T("US.B.Selected"), Indicator: true));
                continue;
            }
            items.Add(new("mode:" + mode, FieldText.Value(mode), T("US.Panel.Route." + mode),
                T("US.Panel.Choose"), Writable(() =>
                {
                    if (mode == SettingsMode.Remix) ReviewRemix();
                    else Send(new SetMode(mode));
                })));
        }

        items.Add(new("output-more", T("US.Nav.Advanced.Label"), T("US.Panel.AdvancedOutput"),
            T(moreOutput ? "US.Panel.Less" : "US.Panel.More"), () => moreOutput = !moreOutput));
        if (!moreOutput) return;
        Toggle(SettingsSwitch.Talking, "US.Tuning.ScaleTalking", o.Talking);
        Toggle(SettingsSwitch.EasterEggs, "US.Tuning.EasterEggs", o.EasterEggs);
        items.Add(new("distance", T("US.Nav.Distance.Label"), T("US.Panel.DistanceNote") + $"   {o.Start} → {o.End}",
            FieldText.Value(o.Distance), Writable(() => Send(new SetDistancePreset(o.Distance switch
            {
                SettingsDistance.Conservative => SettingsDistance.Balanced,
                SettingsDistance.Balanced => SettingsDistance.Strong,
                _ => SettingsDistance.Conservative
            }))), T("US.Distance.Preset.Custom"), Writable(() =>
                Edit(T("US.Nav.Distance.Label"), T("US.Panel.RangeNote"), FieldText.Value(o.Start) + " " + FieldText.Value(o.End),
                    s =>
                    {
                        var pair = s.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                        return pair.Length == 2 && Number(pair[0], out var start) && Number(pair[1], out var end)
                            && start >= 15 && end <= 65 && end - start >= 5 ? new SetDistanceRange((float)start, (float)end) : null;
                    }, "US.Panel.RangeNote"))));
    }

    private void ReviewRemix() => dialog = new(T("US.Remix.Confirm.Title"), T("US.Panel.ReviewRemix"),
        T("US.Remix.Confirm.Continue"), () =>
        {
            dialog = new(T("US.Remix.Confirm.Title"), T("US.Remix.Confirm2.Body"), T("US.Remix.Confirm.Enable"),
                () => Send(new SetMode(SettingsMode.Remix)));
            return true;
        });

    private void SystemPage()
    {
        Tabs(screen == Screen.Entries ? 0 : screen == Screen.Diagnostics ? 1 : 2,
            T("US.Panel.Entries"), () => Navigate(Screen.Entries),
            T("US.UI.Nav.Diagnostics"), () => Navigate(Screen.Diagnostics),
            T("US.UI.Nav.Restore"), () => Navigate(Screen.Restore));
        var o = state.Output;
        switch (screen)
        {
            case Screen.Entries:
                Heading(T("US.Panel.Entries"));
                Toggle(SettingsSwitch.MainMenu, "US.UI.MainMenuEntry", o.MainMenu);
                Toggle(SettingsSwitch.Options, "US.UI.OptionsEntry", o.Options);
                items.Add(new("entry-help", T("US.Ice.ModSettings"), T("US.Panel.EntryNote")));
                break;
            case Screen.Diagnostics:
                Diagnostics(o);
                break;
            case Screen.Restore:
                Restore();
                break;
        }
    }

    private void Diagnostics(SettingsOutput o)
    {
        var data = queries.Instances(Query);
        Heading(T("US.Panel.Instances") + (data.Truncated ? "   ·   " + T("US.Panel.Limited") : ""), search: true);
        items.Add(new("diagnostics", T("US.Diagnostics.Logging.Label"), data.Status,
            FieldText.Value(o.Logging), Writable(() => Send(new SetLogging(o.Logging switch
            {
                SettingsLogging.Auto => SettingsLogging.Enabled,
                SettingsLogging.Enabled => SettingsLogging.Disabled,
                _ => SettingsLogging.Auto
            }))), T("US.UI.Refresh"), () => receipt = ""));
        foreach (var entry in data.Items)
        {
            string label = entry.Label + "  ·  " + entry.Id;
            var preferred = entry.LastEvent ?? entry.Latest;
            bool hasState = entry.LastEvent != null && entry.LastEvent != entry.Latest;
            items.Add(new("instance:" + entry.Id, label, Id(preferred.Target) + "   ·   " + DecisionText.Summary(preferred),
                T(entry.LastEvent != null ? "US.Panel.LastEvent" : "US.Panel.Details"),
                () => dialog = new(label, DecisionText.Detail(preferred)),
                T("US.Panel.LastState"), hasState ? () => dialog = new(label, DecisionText.Detail(entry.Latest)) : null));
        }
        foreach (var d in state.Domains)
            foreach (var p in d.Packs)
                if (!p.Available && p.Selected && Matches(Name(d), p.Key))
                    items.Add(new("missing:" + Address(d.Target) + "/" + p.Key, d.Label + " · " + T("US.Basic.Missing"), p.Key));
    }

    private void Restore()
    {
        Heading(T("US.UI.Restore"));
        foreach (var area in new[] { SettingsReset.Distance, SettingsReset.Basics, SettingsReset.Diagnostics })
        {
            string group = T("US.Panel.Reset." + area);
            items.Add(new("reset:" + area, group, "", T("US.Reset.Confirm"), Writable(() =>
                Ask(group, T("US.Reset.Area." + area + ".Confirm"), new ResetSettings(area)))));
        }
        items.Add(new("restore-all", T("US.Reset.RestoreAll"), "", T(showGlobal ? "US.Panel.Less" : "US.Panel.More"),
            () => showGlobal = !showGlobal));
        if (showGlobal)
            items.Add(new("restore-global", T("US.Panel.AllTargets"), T("US.Panel.AllTargetsNote"),
                T("US.Reset.Confirm"), Writable(() => Ask(T("US.Reset.RestoreAll"),
                    T("US.Reset.RestoreAll.Confirm"), new ResetSettings(SettingsReset.All)))));
    }
}
