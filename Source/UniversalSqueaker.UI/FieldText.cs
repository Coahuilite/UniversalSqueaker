using System;
using System.Globalization;
using Verse;

namespace UniversalSqueaker.UI;

internal static class FieldText
{
    internal static string Id(SettingsTarget t) => t.DefName + (t.Child == "" ? "" : " / " + t.Child);

    // HAR can also replace the native Human's Def class. Native identity takes
    // precedence over that framework tag, independently of the localized label.
    internal static string DefinitionKind(SettingsDefinition d) => d.IsXenotype ? "US.B.XenoKind".Translate()
        : d.IsHuman ? "US.Panel.HumanRace".Translate()
        : d.IsHar ? "HAR · " + "US.B.RaceKind".Translate() : "US.B.RaceKind".Translate();

    internal static string DefinitionSource(SettingsDefinition d) =>
        string.IsNullOrWhiteSpace(d.Source) ? d.PackageId : d.Source;

    internal static string Source(string value)
    {
        if (value.StartsWith("package:", StringComparison.Ordinal)) return "US.Panel.Source.Default".Translate();
        if (value.StartsWith("author:", StringComparison.Ordinal))
            return "US.Panel.Source.Author".Translate() + " · " + value[7..];
        if (!value.StartsWith("player:", StringComparison.Ordinal)) return value;
        var parts = value.Split(':');
        if (parts.Length is not (4 or 5) || parts[2] != "") return value;
        string target = parts.Length == 4 ? "US.Panel.ClassDefaults".Translate().ToString()
            : parts[3] + (parts[4] == "" ? "" : " / " + parts[4]);
        return "US.Panel.Source.Player".Translate() + " · " + target;
    }

    internal static string Label(SettingsField field) => (field switch
    {
        SettingsField.Enabled => "US.UI.Field.enabled",
        SettingsField.Scope => "US.Tuning.ActionScope",
        SettingsField.Volume => "US.UI.Field.volume",
        SettingsField.Pitch => "US.UI.Field.pitch",
        SettingsField.InteractionIntervalSeconds => "US.UI.Field.interaction-seconds",
        SettingsField.SimulationIntervalTicks => "US.UI.Field.interval",
        SettingsField.TalkingEnabled => "US.UI.Field.talking",
        SettingsField.AgeEnabled => "US.UI.Field.age",
        SettingsField.MoodEnabled => "US.UI.Field.mood",
        SettingsField.SelectRequirePlayerControlled => "US.Select.PlayerControlled",
        SettingsField.SelectRequireAwake => "US.Select.Awake",
        SettingsField.SelectRequireNotDowned => "US.Select.NotDowned",
        SettingsField.Phase => "US.Tuning.EatPhase",
        SettingsField.NutritionScope => "US.Tuning.EatNutrition",
        SettingsField.DrugScope => "US.Tuning.EatDrug",
        _ => throw new ArgumentOutOfRangeException(nameof(field))
    }).Translate();

    internal static string Value<T>(T value) where T : struct => value switch
    {
        bool on => (on ? "US.B.SwitchOn" : "US.B.SwitchOff").Translate(),
        BehaviorScope.Disabled => "US.Tuning.Scope.Off".Translate(),
        BehaviorScope.AnyOccurrence => "US.Tuning.Scope.Any".Translate(),
        BehaviorScope.ActiveCommand => "US.Tuning.Scope.Command".Translate(),
        EatPhase or EatNutritionScope or EatDrugScope => ("US.Eat." + value).Translate(),
        SettingsDistance => ("US.Distance.Preset." + value).Translate(),
        SettingsMode => ("US.Tuning.Mode." + value).Translate(),
        SettingsLogging => ("US.Diagnostics.Logging." + value).Translate(),
        double number => number.ToString("R", CultureInfo.InvariantCulture),
        float number => number.ToString("R", CultureInfo.InvariantCulture),
        long ticks => ticks.ToString(CultureInfo.InvariantCulture),
        _ => throw new ArgumentOutOfRangeException(nameof(value))
    };
}
