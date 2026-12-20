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
        {
            string owner = value[7..];
            int at = owner.LastIndexOf('@');
            if (at >= 0)
            {
                var layer = owner[(at + 1)..].Split(':');
                if (layer.Length is 4 or 5 && layer[1] == "")
                    owner = owner[..at] + " · " + layer[2] + (layer[3] == "" ? "" : " / " + layer[3])
                        + (layer.Length == 5 && layer[4] == "snapshot" ? " · " + "US.Trace.Snapshot".Translate() : "");
            }
            return "US.Panel.Source.Author".Translate() + " · " + owner;
        }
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
        string number = field.Key == SettingsField.Volume && value is double level
            ? level is > 0 and < .1 ? "<0.1" : VolumeNumber(level)
            : Value(value);
        return field.Key switch
        {
            SettingsField.Volume or SettingsField.Pitch => number + "×",
            SettingsField.InteractionIntervalSeconds => number + " s",
            SettingsField.SimulationIntervalTicks => number + " ticks",
            _ => number
        };
    }

    // The trace has room for an author's exact multiplier, including old values
    // between the steps of the compact volume control.
    internal static string TraceReading(ActionField field) => field switch
    {
        ActionField<bool> { Effective: null, Key: SettingsField.AgeEnabled or SettingsField.MoodEnabled }
            => "US.Trace.UnsetModulation".Translate(),
        ActionField<bool> { Effective: null, Key: SettingsField.SelectRequireAwake
            or SettingsField.SelectRequirePlayerControlled or SettingsField.SelectRequireNotDowned }
            => "US.Trace.UnsetRestriction".Translate(),
        ActionField<bool> f => Reading(f),
        ActionField<long> f => Reading(f),
        ActionField<double> { Key: SettingsField.Volume, Effective: double level } when level > 0 => Value(level) + "×",
        ActionField<double> f => Reading(f),
        ActionField<BehaviorScope> f => Reading(f),
        ActionField<EatPhase> f => Reading(f),
        ActionField<EatNutritionScope> f => Reading(f),
        ActionField<EatDrugScope> f => Reading(f),
        _ => throw new ArgumentOutOfRangeException(nameof(field))
    };

    // A new adjustment uses tenths in the displayed unit. Reading an old value
    // never commits it, including when a draft is opened and closed untouched.
    internal static double RoundLevel(double value) => Math.Round(value, 1, MidpointRounding.AwayFromZero);
    internal static string VolumeNumber(double value) => RoundLevel(value).ToString("0.0", CultureInfo.InvariantCulture);
    internal static float VolumeFactor(double percent) => (float)(RoundLevel(Math.Clamp(percent, 0d, 100d)) / 100d);

    internal static string VolumeLabel(float factor) => factor switch
    {
        > 0f and < .001f => "<0.1%",
        > .999f and < 1f => ">99.9%",
        _ => VolumeEntry(factor) + "%"
    };

    // The editable field needs a number. Preserve sub-step values near both ends
    // so a nonzero saved volume never looks muted and can still be changed to zero.
    internal static string VolumeEntry(float factor) => factor is > 0f and < .001f or > .999f and < 1f
        ? (factor * 100f).ToString("G7", CultureInfo.InvariantCulture)
        : VolumeNumber((double)(decimal)factor * 100d);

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
