namespace UniversalSqueaker.UI.Icespar;

internal sealed partial class SettingsModel
{
    private bool moreOutput, showGlobal;
    private bool showFallbackTable;
    private Action? Writable(Action action) => state.Readable ? action : null;

    private void Toggle(SettingsSwitch key, string label, bool current, string detail = "") =>
        items.Add(new(key.ToString(), T(label), detail, On(current),
            Writable(() => Send(new SetSwitch(key, !current))), Switch: current));

    private void VolumeControls()
    {
        float volume = state.Output.Volume;
        captions[Caption.Level] = FieldText.VolumeLabel(volume);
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
            float next = FieldText.VolumeFactor(current * 100d + points);
            if (next != current) Send(new SetVolume(next));
        }
        actions[Click.Lower] = () => Step(-10f);
        actions[Click.Raise] = () => Step(10f);
    }

    private static readonly SettingsMode[] Modes =
        [SettingsMode.Fallback, SettingsMode.Remix, SettingsMode.Vanilla, SettingsMode.Disabled];

    // The rail shows a compact approximation; opening the field reads the original multiplier.
    private static string FrequencyLabel(double value)
    {
        double shown = value is >= 0.1 and <= 3 ? Math.Round(value, 3) : value;
        return (shown == value ? "" : "≈") + FieldText.Value(shown) + "×";
    }

    private void OutputPage()
    {
        Heading(T("US.Ice.Global"));
        var o = state.Output;
        items.Add(new("mode", T("US.Ice.PlaybackMode"), T("US.Panel.Route." + o.Mode),
            FieldText.Value(o.Mode), Indicator: !state.Readable,
            Mode: state.Readable ? Array.IndexOf(Modes, o.Mode) : null));
        if (o.Mode == SettingsMode.Fallback)
        {
            items.Add(new("fallback-details", T(o.UseFallbackTable ? "US.Panel.TableOn" : "US.Panel.TableOff"), "",
                T(showFallbackTable ? "US.Panel.Less" : "US.Panel.More"), () => showFallbackTable = !showFallbackTable));
            if (showFallbackTable)
                Toggle(SettingsSwitch.UseFallbackTable, "US.Panel.UseFallbackTable", o.UseFallbackTable,
                    T("US.Panel.UseFallbackTableHint") + " " + T("US.Panel.FallbackAnimals"));
        }

        // Only the quick slider has a range. Custom positive multipliers stay editable.
        bool onScale = o.Activity is >= 0.1 and <= 3;
        items.Add(new("activity", T("US.Native.Frequency"), T(onScale ? "US.Ice.FrequencyHint" : "US.Ice.RateHint"),
            FrequencyLabel(o.Activity), Writable(() => Edit("activity", new SetActivity(o.Activity), T("US.Ice.RateHint"))),
            Indicator: !state.Readable, Rate: state.Readable && onScale ? (float)o.Activity : null));

        items.Add(new("distance-presets", T("US.Ice.Distance"), FieldText.Value(o.Distance),
            Options: state.Readable ? Presets(o.Distance, SettingsDistance.Conservative,
                SettingsDistance.Balanced, SettingsDistance.Strong, value => Send(new SetDistancePreset(value))) : null));
        DistanceField("fade", "US.Ice.FadeStart", "US.Ice.FadeHint", o.Start);
        DistanceField("limit", "US.Ice.FadeEnd", "US.Ice.LimitHint", o.End);

        items.Add(new("output-more", T("US.Nav.Advanced.Label"), T("US.Ice.ExtraSounds"),
            T(moreOutput ? "US.Panel.Less" : "US.Panel.More"), () => moreOutput = !moreOutput));
        if (!moreOutput) return;
        Toggle(SettingsSwitch.Talking, "US.Tuning.ScaleTalking", o.Talking);
        Toggle(SettingsSwitch.EasterEggs, "US.Tuning.EasterEggs", o.EasterEggs);
    }

    private void DistanceField(string key, string title, string hint, float value)
    {
        items.Add(new(key, T(title), T(hint), FieldText.Value(value), Writable(() =>
        {
            // Read both ends after the previous field has been resolved.
            var output = state.Output;
            Edit(key, new SetDistanceRange(output.Start, output.End), T("US.Ice.RangeLimits"));
        }), Indicator: !state.Readable));
    }

    private void PickMode(SettingsMode mode)
    {
        if (mode == state.Output.Mode) return;
        if (mode == SettingsMode.Remix) ReviewRemix();
        else Send(new SetMode(mode));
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
            T("US.Ice.WindowMenu"), () => Navigate(Screen.Entries),
            T("US.UI.Nav.Diagnostics"), () => Navigate(Screen.Diagnostics),
            T("US.UI.Nav.Restore"), () => Navigate(Screen.Restore));
        var o = state.Output;
        switch (screen)
        {
            case Screen.Entries:
                Heading(T("US.Ice.WindowMenu"));
                Toggle(SettingsSwitch.MainMenu, "US.UI.MainMenuEntry", o.MainMenu);
                Toggle(SettingsSwitch.Options, "US.UI.OptionsEntry", o.Options);
                Toggle(SettingsSwitch.MoveWholeWindow, "US.Ice.MoveWholeWindow", o.MoveWholeWindow,
                    T(o.MoveWholeWindow ? "US.Ice.MoveLive" : "US.Ice.MoveOutline"));
                items.Add(new("window", T("US.Ice.WindowBounds"), T("US.Ice.ResetGesture")));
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
        flags[Flag.HasNotice] = true;
        captions[Caption.Notice] = DecisionText.Current(state);
        var data = queries.Instances(Query);
        Heading(T("US.Panel.Instances") + (data.Truncated ? "   ·   " + T("US.Panel.Limited") : ""), search: true);
        items.Add(new("diagnostics", T("US.Diagnostics.Logging.Label"), FieldText.Value(o.Logging),
            Options: state.Readable ? Presets(o.Logging, SettingsLogging.Disabled, SettingsLogging.Auto,
                SettingsLogging.Enabled, value => { if (value != o.Logging) Send(new SetLogging(value)); }) : null));
        bool empty = data.Items.Count == 0 && data.Status == "" && string.IsNullOrWhiteSpace(Query);
        items.Add(new("refresh", T(empty ? "US.Native.NoEventsTitle" : "US.Panel.Instances"),
            empty ? T("US.Native.NoEvents") : data.Status, T("US.UI.Refresh"), () => receipt = ""));
        foreach (var entry in data.Items)
        {
            string label = entry.Label + "  ·  " + entry.Id;
            var preferred = entry.LastEvent ?? entry.Latest;
            bool hasState = entry.LastEvent != null && entry.LastEvent != entry.Latest;
            string recorded = DecisionText.Recorded(preferred, entry.LastEvent != null);
            items.Add(new("instance:" + entry.Id, label, recorded + " · " + DecisionText.Summary(preferred) + " · " + Id(preferred.Target),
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
