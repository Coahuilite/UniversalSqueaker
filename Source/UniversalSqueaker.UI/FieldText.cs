using System;
using System.Globalization;
using Verse;

namespace UniversalSqueaker.UI;

internal static class FieldText
{
    internal static string Id(SettingsTarget t) => t.DefName + (t.Child == "" ? "" : " / " + t.Child);

    // Rows may be rebuilt outside OnGUI. Budget in logical body-font units,
    // never split a text element, and spend space on the actual match first.
    internal static string Excerpt(string text, int width, string query)
    {
        static int Units(char c) => c switch
        {
            'i' or 'l' or 't' or ' ' or '.' or ':' or '/' or '·' => 5,
            'M' or 'W' or 'm' or 'w' => 14,
            >= 'A' and <= 'Z' => 11,
            < '\u0080' => 9,
            _ => 16
        };

        int used = 0;
        foreach (char c in text)
        {
            used += Units(c);
            if (used > width) break;
        }
        if (used <= width || text.Length == 0) return text;
        int match = query.Length == 0 ? -1 : text.IndexOf(query, StringComparison.OrdinalIgnoreCase);
        int[] starts = StringInfo.ParseCombiningCharacters(text);
        int left = 0;
        while (left + 1 < starts.Length && starts[left + 1] <= match) left++;
        int right = left;
        int room = width - (left == 0 ? 15 : 30);
        while (right < starts.Length && (right == left || starts[right] < match + query.Length))
        {
            int size = Units(text[starts[right]]);
            if (right != left && room < size) break;
            room -= size;
            right++;
        }
        while (room > 0)
        {
            bool before = left > 0 && room >= Units(text[starts[left - 1]]);
            if (before) room -= Units(text[starts[--left]]);
            if (right < starts.Length && room >= Units(text[starts[right]]))
                room -= Units(text[starts[right++]]);
            else if (!before) break;
        }
        int end = right == starts.Length ? text.Length : starts[right];
        return (left == 0 ? "" : "…") + text[starts[left]..end] + (right == starts.Length ? "" : "…");
    }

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

    internal static string OutputLabel(OutputStatus status) => status switch
    {
        { Off: true, Muted: true } => "US.Panel.OffMuted".Translate(),
        { Off: true } => "US.Panel.Off".Translate(),
        { Muted: true } => "US.Panel.Muted".Translate(),
        _ => ""
    };

    internal static string Reading<TValue>(ActionField<TValue> field) where TValue : struct
    {
        if (field.Effective is not { } value) return "—";
        if (field is ActionField<double> { Key: SettingsField.Volume, Effective: 0d })
            return "0× · " + "US.Panel.Muted".Translate();
        string number = Value(value);
        return field.Key switch
        {
            SettingsField.Volume or SettingsField.Pitch => number + "×",
            SettingsField.InteractionIntervalSeconds => number + " s",
            SettingsField.SimulationIntervalTicks => number + " ticks",
            _ => number
        };
    }

    // Compact readouts use two decimal places without rounding a real level to mute or full.
    internal static string VolumeLabel(float factor) => factor switch
    {
        > 0f and < .0001f => "<0.01%",
        > .9999f and < 1f => ">99.99%",
        _ => factor.ToString("0.##%", CultureInfo.InvariantCulture)
    };

    // Scale the stored float's shortest decimal, not its binary approximation.
    // Nine significant digits suffice to round-trip a float through the editor.
    internal static string VolumeEntry(float factor)
    {
        double value = double.Parse(Value(factor), CultureInfo.InvariantCulture);
        return (value * 100d).ToString("G9", CultureInfo.InvariantCulture);
    }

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
