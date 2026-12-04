using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Xml;
using System.Globalization;

namespace UniversalSqueaker;

// One commit baseline and one chronological operation list, shared by all callers. Window tokens
// identify only the two authoritatively editable fields of this phase; external changes remain
// independent even when the window and the maintenance pump have overlapping lifetimes.
internal sealed class BasicSettingsJournal
{
    internal sealed class Snapshot
    {
        internal readonly float Volume;
        internal readonly VoicePackSelectionRecord[] Rows;
        internal Snapshot(GameSettings settings)
        {
            Volume = settings.globalVolumeFactor;
            Rows = settings.voicePackSelections.Select(Copy).ToArray();
        }
    }

    private sealed class Change
    {
        internal Guid? Session;
        internal long Generation;
        internal float? Volume;
        internal Tuple<SqueakVoicePackScope, string, string>? Domain;
        internal VoicePackSelectionRecord[] Rows = Array.Empty<VoicePackSelectionRecord>();
    }

    private Snapshot committed, observed;
    private readonly List<Change> pending = new();
    internal BasicSettingsJournal(GameSettings settings) { committed = observed = new Snapshot(settings); }

    private static VoicePackSelectionRecord Copy(VoicePackSelectionRecord row) => new()
    {
        scope = row.scope, raceDefName = row.raceDefName, xenotypeDefName = row.xenotypeDefName,
        enabledPackKeys = new(row.enabledPackKeys),
    };
    private static Tuple<SqueakVoicePackScope, string, string> Key(VoicePackSelectionRecord row)
        => Tuple.Create(row.scope, row.raceDefName, row.xenotypeDefName);
    private static bool Same(VoicePackSelectionRecord[] first, VoicePackSelectionRecord[] second)
        => first.Length == second.Length && first.Zip(second, (a, b) => a.enabledPackKeys.SequenceEqual(b.enabledPackKeys, StringComparer.Ordinal)).All(x => x);

    internal void Observe(GameSettings settings, Guid? token, long generation)
    {
        var next = new Snapshot(settings);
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
        // A legal non-window setter for an advanced field still owns a pending generation.
        if (pending.Count == count && token == null) pending.Add(new Change { Generation = generation });
        observed = next;
    }

    internal bool HasSession(Guid token) => pending.Any(change => change.Session == token);
    internal bool Remaining => pending.Count != 0;
    internal bool OnlyWindowEdits(long generation)
    {
        var covered = pending.Where(change => change.Generation <= generation).ToArray();
        return covered.Length != 0 && covered.All(change => change.Session.HasValue);
    }
    internal void Confirm(long generation, Snapshot written)
    {
        committed = written;
        pending.RemoveAll(change => change.Generation <= generation);
    }

    // A later edit of an unrelated disk subtree can be carried verbatim by a basic transaction.
    // The exact fields/rows this window is replacing must still match the loaded/committed proof.
    internal static bool CanCarryChangedDocument(byte[] baseline, byte[] actual)
    {
        var old = Read(baseline).DocumentElement![UsConfigFormat.SettingsKey]!;
        var current = Read(actual).DocumentElement![UsConfigFormat.SettingsKey]!;
        // The shared in-memory basic baseline must still denote the complete committed basic
        // values; an externally changed basic row cannot be silently adopted on discard.
        return old["outputVolume"]?.OuterXml == current["outputVolume"]?.OuterXml
            && old["audioSelections"]?.OuterXml == current["audioSelections"]?.OuterXml;
    }

    internal static void RequireWrittenBasic(byte[] bytes, Snapshot expected)
    {
        var written = Read(bytes).DocumentElement![UsConfigFormat.SettingsKey]!;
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
    }

    internal void Discard(Guid token, GameSettings settings)
    {
        pending.RemoveAll(change => change.Session == token);
        var volume = committed.Volume;
        var rows = committed.Rows.Select(Copy).ToList();
        foreach (var change in pending)
        {
            if (change.Volume.HasValue) volume = change.Volume.Value;
            if (change.Domain != null)
            {
                rows.RemoveAll(row => Key(row).Equals(change.Domain));
                rows.AddRange(change.Rows.Select(Copy));
            }
        }
        settings.globalVolumeFactor = volume;
        settings.voicePackSelections = rows;
        observed = new Snapshot(settings);
    }

    // A basic edit must not reserialize unrelated advanced data. Transfer the exact original
    // fields/rows untouched; the complete Scribe candidate supplies only the changed parts.
    // A row with unknown content that would have to be removed/merged ambiguously is refused.
    internal void PreserveUnedited(string staging, byte[] original, long generation)
    {
        XmlDocument before = Read(original);
        XmlDocument proposed = Read(File.ReadAllBytes(staging));
        XmlElement settings = before.DocumentElement![UsConfigFormat.SettingsKey]!;
        XmlElement written = proposed.DocumentElement![UsConfigFormat.SettingsKey]!;
        if (pending.Any(change => change.Generation <= generation && change.Volume.HasValue))
        {
            var old = settings["outputVolume"];
            if (old != null && (old.HasAttributes || old.ChildNodes.OfType<XmlElement>().Any()))
                throw new InvalidDataException("UnknownVolumeContent");
            ReplaceField(settings, written, "outputVolume");
        }
        var changed = pending.Where(change => change.Generation <= generation && change.Domain != null).Select(change => change.Domain!).Distinct().ToArray();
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
                    if (row.HasAttributes || row.ChildNodes.OfType<XmlElement>().Any(x =>
                        x.Name != "scope" && x.Name != "raceDefName" && x.Name != "xenotypeDefName" && x.Name != "enabledPackKeys"
                        || x.HasAttributes || x.Name == "enabledPackKeys" && x.ChildNodes.OfType<XmlElement>().Any(k => k.Name != "li" || k.HasAttributes || k.ChildNodes.OfType<XmlElement>().Any())
                        || x.Name != "enabledPackKeys" && x.ChildNodes.OfType<XmlElement>().Any()))
                        throw new InvalidDataException("UnknownSelectionRowContent");
                    existing.RemoveChild(row);
                }
                foreach (var row in selectedRows) existing.AppendChild(before.ImportNode(row, true));
            }
        }
        before.Save(staging);
    }

    private static XmlDocument Read(byte[] bytes)
    {
        var document = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
        using var input = new MemoryStream(bytes, false);
        using var reader = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        document.Load(reader);
        return document;
    }

    private static Tuple<SqueakVoicePackScope, string, string> ReadKey(XmlElement row)
    {
        if (row.Name != "li") throw new InvalidDataException("UnknownAudioSelectionRow");
        if (row.ChildNodes.OfType<XmlElement>().Where(field =>
            field.Name == "scope" || field.Name == "raceDefName" || field.Name == "xenotypeDefName" || field.Name == "enabledPackKeys")
            .GroupBy(field => field.Name, StringComparer.Ordinal).Any(group => group.Count() != 1))
            throw new InvalidDataException("AmbiguousAudioSelectionRow");
        if (!Enum.TryParse(row["scope"]?.InnerText ?? "Unspecified", out SqueakVoicePackScope scope))
            throw new InvalidDataException("UnknownAudioSelectionScope");
        return Tuple.Create(scope, row["raceDefName"]?.InnerText ?? "", row["xenotypeDefName"]?.InnerText ?? "");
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
