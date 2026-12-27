using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Xml;
using System.Globalization;

namespace UniversalSqueaker;

// Both surfaces share a window token. A discard replays later non-window changes, not the
// window's starting snapshot. Merge explicit intents back into the proven product file.
internal sealed partial class SettingsJournal
{
    internal sealed class Snapshot
    {
        internal readonly float Volume;
        internal readonly VoicePackSelectionRecord[] Rows;
        internal readonly WindowOptions Options;
        internal readonly ActionTuningRecord[] Actions;
        internal readonly ActionAddress? Replaced;
        internal readonly string Sources;
        internal Snapshot(GameSettings settings, Snapshot? previous = null, bool writing = false)
        {
            Volume = settings.globalVolumeFactor;
            Rows = settings.voicePackSelections.Select(Copy).ToArray();
            Options = new WindowOptions(settings);
            Sources = (writing ? settings.StagedBehaviorSourcesXml : null) ?? settings.behaviorSourcesXml;
            var tuning = writing ? settings.StagedActionTuning ?? settings.actionTuning : settings.actionTuning;
            if (writing && settings.StagedReplacement is { } row) Replaced = ActionKey(row);
            Actions = previous != null && SameActions(previous.Actions, tuning)
                ? previous.Actions : tuning.Select(ActionTuningRecord.Clone).ToArray();
        }
    }

    internal readonly struct WindowOptions
    {
        internal readonly bool Enabled;
        private readonly double activity;
        private readonly SqueakDistancePreset preset;
        private readonly Verse.FloatRange distance;
        private readonly SqueakDevLoggingMode logging;
        private readonly bool talking, eggs, menu, options, indicator, localized, intro, moveWholeWindow;
        private readonly string swatch;

        internal WindowOptions(GameSettings s)
        {
            Enabled = s.enabled; activity = s.activity; preset = s.distancePreset; distance = s.distanceRange;
            logging = s.devLoggingMode; talking = s.scaleFrequencyWithTalking; eggs = s.allowEasterEggSounds;
            menu = s.showMainMenuEntry; options = s.showOptionsEntry; indicator = s.showCameraIndicator;
            moveWholeWindow = s.moveWholeWindow;
            localized = s.localizeDebugActions; intro = s.uiIntroCollapsed; swatch = s.uiSwatchId;
        }

        internal void Restore(GameSettings s, WindowOptions? prior = null)
        {
            if (Enabled != prior?.Enabled) s.enabled = Enabled;
            if (activity != prior?.activity) s.activity = activity;
            if (preset != prior?.preset || distance.min != prior?.distance.min || distance.max != prior?.distance.max)
            { s.distancePreset = preset; s.distanceRange = distance; }
            if (logging != prior?.logging) s.devLoggingMode = logging;
            if (talking != prior?.talking) s.scaleFrequencyWithTalking = talking;
            if (eggs != prior?.eggs) s.allowEasterEggSounds = eggs;
            if (menu != prior?.menu) s.showMainMenuEntry = menu;
            if (options != prior?.options) s.showOptionsEntry = options;
            if (moveWholeWindow != prior?.moveWholeWindow) s.moveWholeWindow = moveWholeWindow;
            if (indicator != prior?.indicator) s.showCameraIndicator = indicator;
            if (localized != prior?.localized) s.localizeDebugActions = localized;
            if (intro != prior?.intro) s.uiIntroCollapsed = intro;
            if (swatch != prior?.swatch) s.uiSwatchId = swatch;
        }

        internal IEnumerable<string> Changed(WindowOptions prior)
        {
            if (Enabled != prior.Enabled) yield return "enabled";
            if (activity != prior.activity) yield return "activity";
            if (preset != prior.preset) yield return "distancePreset";
            if (distance.min != prior.distance.min || distance.max != prior.distance.max) yield return "outputDistance";
            if (logging != prior.logging) yield return "diagnosticLogging";
            if (talking != prior.talking) yield return "talkingFrequency";
            if (eggs != prior.eggs) yield return "eggParticipation";
            if (menu != prior.menu) yield return "showMainMenuEntry";
            if (options != prior.options) yield return "showOptionsEntry";
            if (moveWholeWindow != prior.moveWholeWindow) yield return "moveWholeWindow";
            if (indicator != prior.indicator) yield return "cameraIndicator";
            if (localized != prior.localized) yield return "localizedDebugMenu";
            if (intro != prior.intro) yield return "overviewIntroCollapsed";
            if (swatch != prior.swatch) yield return "appearanceSwatch";
        }
    }

    private sealed class Change
    {
        internal Guid? Session;
        internal long Generation;
        internal float? Volume;
        internal (SqueakVoicePackScope Scope, string Race, string Child, string Object)? Domain;
        internal Action<GameSettings>? Advanced;
        internal bool SwitchOnly;
        internal ActionAddress? Address;
        internal SettingsField[]? Fields;
        internal VoicePackSelectionRecord[] Rows = Array.Empty<VoicePackSelectionRecord>();
    }

    private Snapshot committed, observed;
    private readonly List<Change> pending = new();
    internal SettingsJournal(GameSettings settings) { committed = observed = new Snapshot(settings); }

    private static VoicePackSelectionRecord Copy(VoicePackSelectionRecord row) => new()
    {
        scope = row.scope, raceDefName = row.raceDefName, xenotypeDefName = row.xenotypeDefName,
        objectDefName = row.objectDefName, enabledPackKeys = new(row.enabledPackKeys),
    };
    private static (SqueakVoicePackScope, string, string, string) Key(VoicePackSelectionRecord row)
        => (row.scope, row.raceDefName, row.xenotypeDefName, row.objectDefName);
    internal readonly record struct ActionAddress(string Family, string Namespace, string Object, string Race, string Child, string Action);
    internal static ActionAddress ActionKey(ActionTuningRecord row)
        => new(row.serviceFamily, row.targetNamespace, row.objectTarget, row.raceDefName, row.xenotypeDefName, row.actionKey);
    private static bool SameActions(IReadOnlyList<ActionTuningRecord> a, IReadOnlyList<ActionTuningRecord> b)
    {
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; ++i) if (!a[i].SameDisplayInputs(b[i])) return false;
        return true;
    }
    private static bool Same(VoicePackSelectionRecord[] first, VoicePackSelectionRecord[] second)
        => first.Length == second.Length && first.Zip(second, (a, b) => a.enabledPackKeys.SequenceEqual(b.enabledPackKeys, StringComparer.Ordinal)).All(x => x);

    internal void Observe(GameSettings settings, Guid? token, long generation, SettingsField? field, bool resetBasics)
    {
        var next = new Snapshot(settings, observed);
        int count = pending.Count;
        if (!next.Volume.Equals(observed.Volume))
            pending.Add(new Change { Session = token, Generation = generation, Volume = next.Volume });
        foreach (var domain in observed.Rows.Select(Key).Concat(next.Rows.Select(Key)).Distinct())
        {
            var before = observed.Rows.Where(r => Key(r).Equals(domain)).ToArray();
            var after = next.Rows.Where(r => Key(r).Equals(domain)).ToArray();
            if (!Same(before, after))
                pending.Add(new Change { Session = token, Generation = generation, Domain = domain, Rows = after });
        }
        var oldOptions = observed.Options;
        var options = next.Options;
        if (!oldOptions.Equals(options))
            pending.Add(new Change { Session = token, Generation = generation, Advanced = s => options.Restore(s, oldOptions),
                SwitchOnly = options.Changed(oldOptions).All(name => name == "enabled") });
        if (!ReferenceEquals(observed.Actions, next.Actions))
        {
            var oldRows = observed.Actions.ToLookup(ActionKey);
            var newRows = next.Actions.ToLookup(ActionKey);
            foreach (var key in oldRows.Select(x => x.Key).Union(newRows.Select(x => x.Key)))
            {
                var rows = newRows[key].ToArray();
                var prior = oldRows[key].ToArray();
                if (SameActions(prior, rows)) continue;
                var fields = resetBasics ? BasicFields(key.Action) : field.HasValue ? new[] { field.Value } : null;
                pending.Add(new Change { Session = token, Generation = generation, Address = key, Fields = fields, Advanced = s =>
                {
                    if (fields != null)
                    {
                        s.ReplayField(key, prior, rows);
                        return;
                    }
                    s.actionTuning.RemoveAll(x => ActionKey(x) == key);
                    s.actionTuning.AddRange(rows.Select(ActionTuningRecord.Clone));
                }});
            }
        }
        // A legal non-window setter for an advanced field still owns a pending generation.
        if (pending.Count == count && token == null) pending.Add(new Change { Generation = generation });
        observed = next;
    }

    internal bool HasSession(Guid token) => pending.Any(change => change.Session == token);
    internal bool Remaining => pending.Count != 0;
    internal bool OnlyBasicEdits(long generation)
    {
        var covered = pending.Where(change => change.Generation <= generation).ToArray();
        return covered.Length != 0 && covered.All(change => change.Session.HasValue && (change.Advanced == null || change.SwitchOnly));
    }
    internal void Confirm(long generation, Snapshot written, bool saved = true)
    {
        if (saved) aliases.Clear();
        committed = written;
        pending.RemoveAll(change => change.Generation <= generation);
        if (pending.Count == 0) observed = written;
    }

    // A later edit of an unrelated disk subtree can be carried verbatim by a basic transaction.
    // The exact fields/rows this window is replacing must still match the loaded/committed proof.
    internal static bool CanCarryChangedDocument(byte[] baseline, byte[] actual)
    {
        var old = Read(baseline).DocumentElement![UsConfigFormat.SettingsKey]!;
        var current = Read(actual).DocumentElement![UsConfigFormat.SettingsKey]!;
        // The shared in-memory basic baseline must still denote the complete committed basic
        // values; an externally changed basic row cannot be silently adopted on discard.
        return old.GetAttribute("Class") == current.GetAttribute("Class")
            && old[UsConfigFormat.MarkerKey]?.OuterXml == current[UsConfigFormat.MarkerKey]?.OuterXml
            && old["audioMode"]?.OuterXml == current["audioMode"]?.OuterXml
            && old["useFallbackTable"]?.OuterXml == current["useFallbackTable"]?.OuterXml
            && old["enabled"]?.OuterXml == current["enabled"]?.OuterXml
            && old["outputVolume"]?.OuterXml == current["outputVolume"]?.OuterXml
            && old["audioSelections"]?.OuterXml == current["audioSelections"]?.OuterXml;
    }

    internal static XmlElement RequireWrittenBasic(byte[] bytes, Snapshot expected)
    {
        var written = Read(bytes).DocumentElement![UsConfigFormat.SettingsKey]!;
        if (!bool.TryParse(written["enabled"]?.InnerText, out bool enabled) || enabled != expected.Options.Enabled)
            throw new InvalidDataException("ConfigStagedEnabledMismatch");
        float volume = 1f;
        if (written["outputVolume"] is XmlElement field
            && !float.TryParse(field.InnerText, NumberStyles.Float, CultureInfo.CurrentCulture, out volume)
            && !float.TryParse(field.InnerText, NumberStyles.Float, CultureInfo.InvariantCulture, out volume))
            throw new InvalidDataException("ConfigStagedVolumeInvalid");
        if (!volume.Equals(expected.Volume)) throw new InvalidDataException("ConfigStagedVolumeMismatch");
        var rows = (written["audioSelections"]?.ChildNodes.OfType<XmlElement>() ?? Enumerable.Empty<XmlElement>()).ToArray();
        if (rows.Length != expected.Rows.Length) throw new InvalidDataException("ConfigStagedSelectionCountMismatch");
        for (int index = 0; index < rows.Length; index++)
        {
            var keys = rows[index]["enabledPackKeys"]?.ChildNodes.OfType<XmlElement>().Select(key => key.InnerText)
                ?? Enumerable.Empty<string>();
            if (!ReadKey(rows[index]).Equals(Key(expected.Rows[index]))
                || !keys.SequenceEqual(expected.Rows[index].enabledPackKeys, StringComparer.Ordinal))
                throw new InvalidDataException("ConfigStagedSelectionMismatch");
        }
        return written;
    }

    internal void Discard(Guid token, GameSettings settings)
    {
        bool advanced = pending.Any(change => change.Session == token && change.Advanced != null);
        pending.RemoveAll(change => change.Session == token);
        if (advanced)
        {
            committed.Options.Restore(settings);
            settings.actionTuning = committed.Actions.Select(ActionTuningRecord.Clone).ToList();
        }
        var volume = committed.Volume;
        var rows = committed.Rows.Select(Copy).ToList();
        foreach (var change in pending)
        {
            if (advanced) change.Advanced?.Invoke(settings);
            if (change.Volume.HasValue) volume = change.Volume.Value;
            if (change.Domain != null)
            {
                rows.RemoveAll(row => Key(row) == change.Domain.Value);
                rows.AddRange(change.Rows.Select(Copy));
            }
        }
        settings.globalVolumeFactor = volume;
        settings.voicePackSelections = rows;
        observed = new Snapshot(settings);
        if (advanced)
        {
            settings.NotifyDistanceRuntimeChanged();
            settings.ApplySettingsRuntimeSideEffects(false);
            Patch_DebugTabMenu_Actions.SetEnabled(settings.localizeDebugActions);
        }
    }

    // The complete Scribe candidate supplies only the parts the player changed.
    internal void PreserveUnedited(string staging, UsConfigFormat.Snapshot original, XmlElement written, long generation,
        Snapshot next, string? stagedSources)
    {
        XmlElement settings = ReadSettings(original.Bytes!);
        XmlDocument before = settings.OwnerDocument!;
        if (original.State == UsConfigFormat.DiskState.Legacy)
        {
            // A first edit of just volume or one selection still upgrades the wrapper.
            // Preserve all unrelated settings, including any advanced rows verbatim.
            ReplaceField(settings, written, UsConfigFormat.MarkerKey);
            ReplaceField(settings, written, "audioMode");
            ReplaceField(settings, written, "useFallbackTable");
            ReplaceField(settings, written, "enabled");
        }
        foreach (string name in next.Options.Changed(committed.Options)) ReplaceField(settings, written, name);
        if (stagedSources != null || next.Sources != committed.Sources)
        {
            if ((written["behaviorSources"]?.InnerText ?? "") != next.Sources)
                throw new InvalidDataException("ConfigStagedSourceMismatch");
            ReplaceField(settings, written, "behaviorSources");
        }
        MergeActions(settings, written, next, generation);
        if (pending.Any(change => change.Generation <= generation && change.Volume.HasValue))
        {
            var old = settings["outputVolume"];
            if (old != null && (old.HasAttributes || old.ChildNodes.OfType<XmlElement>().Any()))
                throw new InvalidDataException("UnknownVolumeContent");
            ReplaceField(settings, written, "outputVolume");
        }
        var changed = pending.Where(change => change.Generation <= generation && change.Domain != null).Select(change => change.Domain!.Value).Distinct().ToArray();
        if (changed.Length != 0)
        {
            var existing = settings["audioSelections"];
            var candidate = written["audioSelections"];
            if (existing == null)
            {
                existing = before.CreateElement("audioSelections");
                settings.AppendChild(existing);
            }
            if (existing.HasAttributes)
            {
                if (existing.Attributes.Count != 1 || !existing.GetAttribute("IsNull").Equals("True", StringComparison.OrdinalIgnoreCase)
                    || existing.ChildNodes.OfType<XmlElement>().Any())
                    throw new InvalidDataException("UnknownAudioSelectionsAttributes");
                existing.RemoveAttribute("IsNull");
            }
            var rows = existing.ChildNodes.OfType<XmlElement>().ToArray();
            var newRows = candidate?.ChildNodes.OfType<XmlElement>().ToArray() ?? Array.Empty<XmlElement>();
            foreach (var domain in changed)
            {
                var oldRows = rows.Where(row => ReadKey(row).Equals(domain)).ToArray();
                var selectedRows = newRows.Where(row => ReadKey(row).Equals(domain)).ToArray();
                if (selectedRows.Length == 1 && oldRows.Length == 1)
                {
                    // There is an unambiguous surviving identity. Preserve even extensions on
                    // this row, replacing only the known list the actual pack command changed.
                    var keys = oldRows[0]["enabledPackKeys"];
                    if (keys != null)
                    {
                        if (keys.Attributes.Count != 0 && !(keys.Attributes.Count == 1 && keys.GetAttribute("IsNull") == "True"))
                            throw new InvalidDataException("UnknownPackKeysAttributes");
                        if (keys.ChildNodes.OfType<XmlElement>().Any(x => x.Name != "li" || x.HasAttributes || x.ChildNodes.OfType<XmlElement>().Any()))
                            throw new InvalidDataException("UnknownPackKeyContent");
                    }
                    ReplaceField(oldRows[0], selectedRows[0], "enabledPackKeys");
                    continue;
                }
                foreach (var row in oldRows)
                {
                    UsConfigFormat.RequireReplaceableSelection(row);
                    existing.RemoveChild(row);
                }
                foreach (var row in selectedRows) existing.AppendChild(before.ImportNode(row, true));
            }
        }
        using var output = XmlWriter.Create(staging, new XmlWriterSettings { NewLineHandling = NewLineHandling.Entitize });
        before.Save(output);
    }

    internal static XmlDocument Read(byte[] bytes)
    {
        var document = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
        using var input = new MemoryStream(bytes, false);
        using var reader = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        document.Load(reader);
        return document;
    }

    private static (SqueakVoicePackScope, string, string, string) ReadKey(XmlElement row)
    {
        if (row.Name != "li") throw new InvalidDataException("UnknownAudioSelectionRow");
        if (row.ChildNodes.OfType<XmlElement>().Where(field =>
            field.Name == "scope" || field.Name == "raceDefName" || field.Name == "xenotypeDefName" || field.Name == "objectDefName" || field.Name == "enabledPackKeys")
            .GroupBy(field => field.Name, StringComparer.Ordinal).Any(group => group.Count() != 1))
            throw new InvalidDataException("AmbiguousAudioSelectionRow");
        if (!Enum.TryParse(row["scope"]?.InnerText ?? "Unspecified", out SqueakVoicePackScope scope))
            throw new InvalidDataException("UnknownAudioSelectionScope");
        return (scope, row["raceDefName"]?.InnerText ?? "", row["xenotypeDefName"]?.InnerText ?? "",
            row["objectDefName"]?.InnerText ?? "");
    }

    private static void ReplaceField(XmlElement old, XmlElement candidate, string name)
    {
        var previous = old[name];
        var next = candidate[name];
        if (previous != null && next != null) old.ReplaceChild(old.OwnerDocument!.ImportNode(next, true), previous);
        else if (previous != null) old.RemoveChild(previous);
        else if (next != null) old.AppendChild(old.OwnerDocument!.ImportNode(next, true));
    }
}
