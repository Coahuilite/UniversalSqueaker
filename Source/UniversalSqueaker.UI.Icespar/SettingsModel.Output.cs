namespace UniversalSqueaker.UI.Icespar;

internal sealed partial class SettingsModel
{
    private bool moreOutput, showGlobal;
    private Action? Writable(Action action) => state.Readable ? action : null;

    private void Toggle(SettingsSwitch key, string label, bool current) =>
        items.Add(new(key.ToString(), T(label), On(current), T(current ? "US.Ice.TurnOff" : "US.Ice.TurnOn"),
            Writable(() => Send(new SetSwitch(key, !current)))));

    private void VolumeControls()
    {
        float volume = state.Output.Volume;
        captions[Caption.Level] = (volume * 100f).ToString("0.##") + "%";
        flags[Flag.ShowLevel] = state.Readable;
        captions[Caption.Volume] = (state.Readable ? T("US.Basic.Volume") : captions[Caption.Level])
            + " · " + FieldText.Value(state.Output.Mode);
        flags[Flag.CanAdjust] = state.Readable;
        if (!state.Readable) return;

        // The rail and exact editor use percentages, not the audio signal.
        Button(Click.Level, captions[Caption.Level], () =>
            Edit("level", new SetVolume(volume), T("US.Panel.VolumeNote")));
        // ResolveEdit may have just changed the level. Step from its readback.
        void Step(float points)
        {
            float current = state.Output.Volume;
            float next = Math.Clamp(MathF.Round(current * 100f) + points, 0f, 100f) / 100f;
            if (next != current) Send(new SetVolume(next));
        }
        actions[Click.Lower] = () => Step(-10f);
        actions[Click.Raise] = () => Step(10f);
    }

    private void OutputPage()
    {
        Heading(T("US.UI.Output"), () => Navigate(Screen.Voices));
        var o = state.Output;
        string frequency = FieldText.Value(o.Activity) + "×";
        bool active = editing == "activity";
        float rate = (float)o.Activity;
        items.Add(new("activity", T("US.Native.Frequency"), active ? frequency + "  ·  " + T("US.Ice.RateHint")
                : T("US.Ice.RateSteps"), frequency,
            Writable(() => Edit("activity", new SetActivity(o.Activity), T("US.Native.Frequency") + "  ·  ×")),
            Indicator: !state.Readable, Rate: state.Readable && !active && rate > 0 && float.IsFinite(rate) ? rate : null));
        foreach (var mode in new[] { SettingsMode.Fallback, SettingsMode.Remix, SettingsMode.Vanilla, SettingsMode.Disabled })
        {
            Option("mode:" + mode, FieldText.Value(mode), T("US.Panel.Route." + mode),
                o.Mode == mode, Writable(() =>
                {
                    if (mode == SettingsMode.Remix) ReviewRemix();
                    else Send(new SetMode(mode));
                }));
        }

        items.Add(new("output-more", T("US.Nav.Advanced.Label"), T("US.Panel.AdvancedOutput"),
            T(moreOutput ? "US.Panel.Less" : "US.Panel.More"), () => moreOutput = !moreOutput));
        if (!moreOutput) return;
        Toggle(SettingsSwitch.Talking, "US.Tuning.ScaleTalking", o.Talking);
        Toggle(SettingsSwitch.EasterEggs, "US.Tuning.EasterEggs", o.EasterEggs);
        string range = T("US.Nav.Distance.Label");
        items.Add(new("distance", range, T("US.Panel.RangeNote"), FieldText.Value(o.Start) + " → " + FieldText.Value(o.End),
            Writable(() => Edit("distance", new SetDistanceRange(o.Start, o.End), range))));
        if (state.Readable)
            items.Add(new("distance-presets", FieldText.Value(o.Distance), Options: Presets(o.Distance,
                SettingsDistance.Conservative, SettingsDistance.Balanced, SettingsDistance.Strong,
                value => Send(new SetDistancePreset(value)))));
    }

    private static Segments Presets<T>(T current, T first, T second, T third, Action<T> choose) where T : struct
    {
        string Label(T value) => Mark(current.Equals(value), FieldText.Value(value));
        return new(Label(first), Label(second), Label(third), () => choose(first), () => choose(second), () => choose(third));
    }

    private void ReviewRemix() => dialog = new(T("US.Remix.Confirm.Title"), T("US.Panel.ReviewRemix"),
        T("US.Remix.Confirm.Continue"), () =>
        {
            dialog = new(T("US.Remix.Confirm.Title"), T("US.Remix.Confirm2.Body"), T("US.Remix.Confirm.Enable"),
                () => Send(new SetMode(SettingsMode.Remix)), Tone: Impact.Review);
            return true;
        }, Tone: Impact.Review);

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
                items.Add(new("window", T("US.Ice.WindowBounds"), "", T("US.Ice.ResetBounds"), resetWindow));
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
        items.Add(new("diagnostics", T("US.Diagnostics.Logging.Label"), FieldText.Value(o.Logging),
            Logging: state.Readable ? o.Logging : null));
        items.Add(new("refresh", T("US.Panel.Instances"), data.Status, T("US.UI.Refresh"), () => receipt = ""));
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
                    items.Add(new("missing:" + Address(d.Target) + "/" + p.Key, d.Label + " · " + T(p.Missing ? "US.Panel.Missing" : "US.Panel.RetainedKey"), p.Key));
    }

    private void Restore()
    {
        Heading(T("US.UI.Restore"));
        foreach (var area in new[] { SettingsReset.Distance, SettingsReset.Basics, SettingsReset.Diagnostics })
        {
            string group = T("US.Panel.Reset." + area);
            Offer("reset:" + area, group, "", group, T("US.Reset.Area." + area + ".Confirm"), new ResetSettings(area));
        }
        items.Add(new("restore-all", T("US.Reset.RestoreAll"), "", T(showGlobal ? "US.Panel.Less" : "US.Panel.More"),
            () => showGlobal = !showGlobal));
        if (showGlobal)
            Offer("restore-global", T("US.Panel.AllTargets"), T("US.Panel.AllTargetsNote"),
                T("US.Reset.RestoreAll"), T("US.Ice.ResetAllNote"), new ResetSettings(SettingsReset.All));
    }
}
