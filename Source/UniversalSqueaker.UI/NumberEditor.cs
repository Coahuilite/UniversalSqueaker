using System;
using System.Globalization;
using Verse;

namespace UniversalSqueaker.UI;

// A single field owns the draft until a successful submit or explicit cancel.
// Text entry does not touch settings, and returning to the original text is a no-op.
internal sealed class NumberEditor
{
    internal SettingsDraft? Draft { get; private set; }

    internal void Cancel() => Draft = null;

    // An interrupted field may be valid without having been submitted.
    // Only a fresh, untouched field can disappear with its window.
    internal void Recover(SettingsDraft? interrupted) =>
        Draft = interrupted is { Changed: true } or { RequiresDecision: true }
            ? interrupted with { RequiresDecision = true } : null;

    internal static string Initial(SettingsCommand original) => original switch
    {
        SetVolume volume => FieldText.VolumeEntry(volume.Value),
        SetActivity activity => FieldText.Value(activity.Value),
        SetDistanceRange range => FieldText.Value(range.Start) + " " + FieldText.Value(range.End),
        SetAction<double> { Field: SettingsField.Volume, Value: { } volumeValue } => FieldText.VolumeNumber(volumeValue),
        SetAction<double> number => number.Value?.ToString("R", CultureInfo.InvariantCulture) ?? "",
        SetAction<long> ticks => ticks.Value?.ToString(CultureInfo.InvariantCulture) ?? "",
        _ => throw new ArgumentOutOfRangeException(nameof(original))
    };

    internal void Begin(SettingsCommand original, string label)
    {
        string initial = Initial(original);
        Draft = new(original, label, initial, initial);
    }

    internal void Write(string value) => Draft = Draft! with { Text = value, Error = "" };

    // Distance is one transaction, even though the player edits one endpoint.
    // Preserve the complete pair across a hand-off, including an empty endpoint.
    internal static string FieldTextOf(SettingsDraft draft, bool end) =>
        draft.Original is not SetDistanceRange ? draft.Text :
        end ? draft.Text[(draft.Text.IndexOf(' ') + 1)..] : draft.Text[..draft.Text.LastIndexOf(' ')];

    internal string WithField(string text, bool end) =>
        Draft?.Original is not SetDistanceRange range ? text :
        end ? FieldText.Value(range.Start) + " " + text : text + " " + FieldText.Value(range.End);

    internal static string Help(SettingsCommand command) => (command switch
    {
        SetVolume => "US.Panel.VolumeNote",
        SetActivity => "US.Activity.Invalid",
        SetDistanceRange => "US.Panel.RangeNote",
        SetAction<double> number => "US.Ice.Input." + number.Field,
        SetAction<long> ticks => "US.Ice.Input." + ticks.Field,
        _ => throw new ArgumentOutOfRangeException(nameof(command))
    }).Translate();

    private static bool Number(string text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);

    private static SettingsCommand? Parse(SettingsDraft edit)
    {
        string text = edit.Text.Trim();
        switch (edit.Original)
        {
            case SetVolume when Number(text, out double percent) && percent is >= 0 and <= 100:
                return new SetVolume(FieldText.VolumeFactor(percent));
            case SetActivity when Number(text, out double activity) && activity > 0:
                return new SetActivity(activity);
            case SetDistanceRange:
                var pair = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (pair.Length == 2 && Number(pair[0], out var start) && Number(pair[1], out var end)
                    && start >= 15 && end <= 65 && end - start >= 5)
                    return new SetDistanceRange((float)start, (float)end);
                break;
            case SetAction<long> ticks:
                if (text.Length == 0) return ticks with { Value = null };
                if (long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out long count))
                    return ticks with { Value = count };
                break;
            case SetAction<double> number:
                if (text.Length == 0) return number with { Value = null };
                if (!Number(text, out var value) || value < 0) break;
                if (number.Field == SettingsField.Pitch && value == 0) break;
                if ((number.Field is SettingsField.Volume or SettingsField.Pitch) && value > float.MaxValue) break;
                if (number.Field == SettingsField.Volume) value = FieldText.RoundLevel(value);
                return number with { Value = value == 0 ? 0 : value };
        }
        return null;
    }

    // Correcting text clears its message, not the need for an explicit decision.
    internal void Review(string error, string? text = null)
    {
        if (Draft is not { } edit) return;
        Draft = edit with { Text = text ?? edit.Text, Error = error, RequiresDecision = true };
    }

    // Cancelling a fresh field never discards an earlier failed file write.
    internal bool CanCancelOnEscape => Draft is { RequiresDecision: false };

    internal bool Resolve(Func<SettingsCommand, SettingsResult> submit, bool explicitApply)
    {
        if (Draft is { RequiresDecision: true } && !explicitApply) return false;
        if (Draft is { Changed: true } edit)
        {
            if (Parse(edit) is not { } command)
            {
                Review(Help(edit.Original));
                return false;
            }
            // A throwing adapter could already have reached the owner. Do not
            // retry that command automatically when handing control back.
            Review("US.Panel.Rejected".Translate());
            var result = submit(command);
            if (result.Outcome == SettingsOutcome.Rejected)
            {
                Review("US.Panel.Rejected".Translate() + " " + result.Detail);
                return false;
            }
        }
        Draft = null;
        return true;
    }
}
