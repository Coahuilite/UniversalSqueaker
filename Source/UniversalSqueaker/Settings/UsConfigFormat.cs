using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;

namespace UniversalSqueaker;

/// <summary>
/// The settings document's real format identity, plus the read-only verdict about the exact physical
/// file a writer is about to replace. BCL only, so the native adapter and the linked offline checks
/// apply one rule: US may replace a file that is genuinely absent, or a whole document whose wrapper,
/// settings element, field vocabulary and single discriminator it can reproduce at its supported
/// format. A newer discriminator, a second or misplaced one, a field this build would drop, unexpected
/// top-level content, or bytes that do not parse to the end are all refused here, before any writer
/// opens a stream - so a refusal never truncates and never writes back an interpretation the file did
/// not give.
///
/// <see cref="Scan"/> is one forward <see cref="XmlReader"/> pass and builds no tree. A refusal is
/// decided by the structure it saw, so it may short-circuit; acceptance is a claim about a whole
/// document, so it needs the end of the file. Absence is proved by the open itself (File.Exists is
/// also false for an inaccessible path). There is no node, depth or size budget, so a legitimately
/// large player document stays writable.
///
/// A commit proof retains the complete bytes of the file it read. Reopen the target
/// before replacement and compare content even when length and timestamps agree.
/// </summary>
internal static class UsConfigFormat
{
    /// <summary>The discriminator key. <c>GameSettings.ExposeData</c> names it; nothing else does.</summary>
    internal const string MarkerKey = "responseConfigurationFormat";
    internal const int Legacy = 1;
    /// <summary>The only document format this build produces.</summary>
    internal const int Supported = 2;
    // The document element Verse LoadedModManager.WriteModSettings opens, and the element Scribe_Deep
    // wraps the settings object in: the two shapes both of US's writers reproduce.
    internal const string RootKey = "SettingsBlock";
    internal const string SettingsKey = "ModSettings";
    // Persisted v1 identity, not a type lookup or a dynamically selected serializer.
    private const string SettingsClass = "UniversalSqueaker.GameSettings";
    // Only these direct fields survive both formats. Disallow mixed settings even
    // when the discriminator follows the fields it governs.
    private static readonly string[] SharedFields =
    {
        MarkerKey, "outputVolume", "activity", "talkingFrequency", "distancePreset",
        "outputDistance", "eggParticipation", "behaviorSources", "audioSelections", "playerResponses",
        "localizedDebugMenu", "cameraIndicator", "diagnosticLogging", "appearanceSwatch",
        "overviewIntroCollapsed", "showMainMenuEntry", "showOptionsEntry", "moveWholeWindow",
    };
    private static readonly string[] V1Fields = [.. SharedFields, "audioMode", "useFallbackTable"];
    private static readonly string[] V2Fields = [.. SharedFields, "enabled"];

    internal enum DiskState
    {
        NewFile,          // the open proved FileNotFoundException/DirectoryNotFoundException
        Legacy,           // known, readable v1 input; preserve a backup before replacing
        Current,          // one understood discriminator, equal to the supported format
        Future,           // discriminator above the supported format: a newer build owns this document
        Older,            // discriminator below the supported format: no unattended replay rule exists
        MarkerMissing,    // parsed to the end, but no discriminator as a direct field: not a migration entry
        MarkerInvalid,    // discriminator present, but not an integer
        MarkerAmbiguous,  // more than one discriminator, or one at a level the loader would not read
        UnknownField,     // a settings field this build neither reads nor writes
        InvalidSwitch,    // missing or invalid explicit v2 switch
        WrongWrapper,     // unexpected document element, or content beside the settings element
        Unparseable,      // damaged, truncated, locked or otherwise unreadable bytes
    }

    internal static bool AllowsRewrite(DiskState state) => state is DiskState.NewFile or DiskState.Legacy or DiskState.Current;

    /// <summary>
    /// Whether a refusal describes a momentary condition rather than a fact about the document. Damaged
    /// or unreadable bytes may be a save caught mid-flight, so only that class may stay retryable on a
    /// bounded backoff; every other refusal is settled for these bytes.
    /// </summary>
    internal static bool IsMomentary(DiskState state) => state == DiskState.Unparseable;

    /// <summary>Fixed reason codes only: no local path, no exception text, no player content.</summary>
    internal static string Reason(DiskState state, int diskFormat) => state switch
    {
        DiskState.NewFile or DiskState.Legacy or DiskState.Current => "",
        DiskState.Future => "ConfigFormatFuture:" + diskFormat.ToString(CultureInfo.InvariantCulture),
        DiskState.Older => "ConfigFormatOlder:" + diskFormat.ToString(CultureInfo.InvariantCulture),
        DiskState.MarkerMissing => "ConfigFormatMarkerMissing",
        DiskState.MarkerInvalid => "ConfigFormatMarkerInvalid",
        DiskState.MarkerAmbiguous => "ConfigFormatMarkerAmbiguous",
        DiskState.UnknownField => "ConfigDocumentFieldUnrecognized",
        DiskState.InvalidSwitch => "ConfigEnabledMissingOrInvalid",
        DiskState.WrongWrapper => "ConfigDocumentWrapperUnrecognized",
        _ => "ConfigDocumentUnreadable",
    };

    /// <summary>Format verdict and the exact content used for comparison and narrow merges.</summary>
    internal sealed class Snapshot
    {
        internal readonly DiskState State;
        internal readonly int Format;
        internal readonly byte[]? Bytes;

        internal Snapshot(DiskState state, int format, byte[]? bytes)
        {
            State = state; Format = format; Bytes = bytes;
        }
    }

    // Immutable and shared; every proof creates its own reader over its own buffer or stream.
    private static readonly XmlReaderSettings ReaderSettings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
        IgnoreComments = true, IgnoreWhitespace = true, CloseInput = false
    };

    /// <summary>Use the same read for the format verdict and the retained content.</summary>
    internal static Snapshot ProveForCommit(string target)
    {
        try
        {
            using var file = new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var bytes = new MemoryStream();
            file.CopyTo(bytes);
            var retained = bytes.ToArray();
            using var input = new MemoryStream(retained, false);
            return new Snapshot(Scan(input, out int format), format, retained);
        }
        catch (FileNotFoundException) { return new Snapshot(DiskState.NewFile, 0, null); }
        catch (DirectoryNotFoundException) { return new Snapshot(DiskState.NewFile, 0, null); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or XmlException
            or ArgumentException or NotSupportedException or System.Security.SecurityException)
        { return new Snapshot(DiskState.Unparseable, 0, null); }
    }

    internal static bool SameDocument(Snapshot earlier, Snapshot later)
    {
        if (earlier.State == DiskState.NewFile) return later.State == DiskState.NewFile;
        return earlier.State == later.State && earlier.Bytes is byte[] a && later.Bytes is byte[] b
            && a.Length == b.Length && SameBytes(a, b, a.Length);
    }

    // The former top-level format lock accepted descendants without checking if ExposeData
    // could carry them. Refuse unsupported shapes rather than let an unrelated save erase them.
    // The complete known v1 row vocabulary is that of VoicePackSelectionRecord and
    // ActionTuningRecord (including retained legacy timing evidence).
    private static readonly string[] SelectionFields =
        { "scope", "raceDefName", "xenotypeDefName", "objectDefName", "enabledPackKeys" };
    private static readonly string[] ResponseFields =
        { "key", "hasEnabled", "enabled", "hasParticipation", "apply" };
    private static readonly string[] ParameterFields = { "key", "value" };
    private static readonly string[] TuningFields =
    {
        "actionKey", "raceDefName", "xenotypeDefName", "serviceFamily", "targetNamespace", "objectTarget",
        "sourcePresetDefName", "hasScope", "scope", "hasEnabled", "enabled",
        "hasSimulationIntervalTicks", "simulationIntervalTicks", "hasHardIntervalTicks", "hardIntervalTicks",
        "hasInteractionIntervalSeconds", "interactionIntervalSeconds", "hasTalkingEnabled", "talkingEnabled",
        "hasVolume", "volume", "hasPitch", "pitch", "hasEatPhase", "eatPhase",
        "hasNutritionScope", "nutritionScope", "hasDrugScope", "drugScope",
        "hasSelectRequirePlayerControlled", "selectRequirePlayerControlled", "hasSelectRequireAwake",
        "selectRequireAwake", "hasSelectRequireNotDowned", "selectRequireNotDowned", "responses", "responseParameters",
    };

    // Check what both readers actually consume before Verse can resolve a nested Class
    // or XElement.Value can flatten a malformed scalar. An unrelated row extension can
    // stay opaque for a narrow edit. A whole-document writer must account for every field.
    internal static void ValidateForLoad(Snapshot snapshot)
    {
        if (snapshot.State != DiskState.NewFile) ValidateDocument(snapshot, allowRowExtensions: true);
    }

    internal static string? ValidateAndReadSettingsClass(Snapshot snapshot)
        => ValidateDocument(snapshot, allowRowExtensions: false);

    private static string? ValidateDocument(Snapshot snapshot, bool allowRowExtensions)
    {
        if (snapshot.State is not (DiskState.Legacy or DiskState.Current) || snapshot.Bytes == null)
            throw new InvalidDataException("ConfigDocumentNotProven");
        var document = new XmlDocument { XmlResolver = null };
        using var input = new MemoryStream(snapshot.Bytes, false);
        using var reader = XmlReader.Create(input, ReaderSettings);
        document.Load(reader);
        var root = document.DocumentElement!;
        RequireAttributes(root);
        var settings = root[SettingsKey]!;
        // Consume only the historic ModSettings marker on this validation copy.
        var marker = settings.GetAttributeNode("Class");
        if (marker != null && marker.Value == SettingsClass)
            settings.RemoveAttributeNode(marker);
        RequireFields(settings, snapshot.State == DiskState.Legacy ? V1Fields : V2Fields, field =>
        {
            if (field.Name == "audioSelections") RequireList(field, row => ValidateRow(row, SelectionFields, allowRowExtensions));
            else if (field.Name == "playerResponses") RequireList(field, row => ValidateRow(row, TuningFields, allowRowExtensions));
            else RequireScalar(field);
        });
        return marker?.Value;
    }

    internal static void RequireReplaceableOverride(XmlElement row) => RequireReplaceable(row, TuningFields);
    internal static void RequireReplaceableSelection(XmlElement row) => RequireReplaceable(row, SelectionFields);

    // The merge retains indentation and comments in the original document.
    // Apply the exact same reader policy as ValidateDocument to a validation copy.
    private static void RequireReplaceable(XmlElement row, string[] fields)
    {
        var document = new XmlDocument { XmlResolver = null };
        using var input = new StringReader(row.OuterXml);
        using var reader = XmlReader.Create(input, ReaderSettings);
        document.Load(reader);
        ValidateRow(document.DocumentElement!, fields, false);
    }

    private static void ValidateRow(XmlElement row, string[] fields, bool extensions)
        => RequireFields(row, fields, value =>
        {
            if (value.Name == "enabledPackKeys") RequireList(value, RequireScalar);
            else if (value.Name == "responses") RequireList(value, child => ValidateRow(child, ResponseFields, extensions));
            else if (value.Name == "responseParameters") RequireList(value, child => ValidateRow(child, ParameterFields, extensions));
            else RequireScalar(value);
        }, extensions);

    private static void RequireFields(XmlElement node, string[] fields, Action<XmlElement> visit,
        bool allowRowExtensions = false)
    {
        if (!allowRowExtensions || node.HasAttribute("Class") || node.HasAttribute("IsNull")) RequireAttributes(node);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (XmlNode child in node.ChildNodes)
        {
            if (child is not XmlElement field || field.NamespaceURI.Length != 0)
                throw new InvalidDataException("ConfigDocumentNestedContentUnrecognized");
            bool known = Array.IndexOf(fields, field.Name) >= 0;
            if (!known && allowRowExtensions) continue;
            if (!known || !seen.Add(field.Name))
                throw new InvalidDataException("ConfigDocumentNestedContentUnrecognized");
            visit(field);
        }
    }

    private static void RequireList(XmlElement node, Action<XmlElement> visit)
    {
        // Scribe represents a missing list as IsNull=True, which the existing loader
        // legitimately normalizes to an empty list. No other attribute is understood.
        if (node.HasAttribute("IsNull") && node.Attributes.Count == 1
            && string.Equals(node.GetAttribute("IsNull"), "True", StringComparison.OrdinalIgnoreCase)
            && !node.HasChildNodes) return;
        RequireAttributes(node);
        foreach (XmlNode child in node.ChildNodes)
        {
            if (child is not XmlElement row || row.Name != "li" || row.NamespaceURI.Length != 0)
                throw new InvalidDataException("ConfigDocumentListContentUnrecognized");
            visit(row);
        }
    }

    private static void RequireScalar(XmlElement field)
    {
        RequireAttributes(field);
        foreach (XmlNode child in field.ChildNodes)
            if (child.NodeType != XmlNodeType.Text && child.NodeType != XmlNodeType.CDATA)
                throw new InvalidDataException("ConfigDocumentScalarContentUnrecognized");
        // Scribe can recover a failed conversion with a default. Do not turn that
        // fallback into a player preference on the next unrelated whole-file edit.
        string name = field.Name;
        if (name.StartsWith("has", StringComparison.Ordinal) || name is "enabled" or "apply" or "talkingEnabled"
            or "talkingFrequency" or "eggParticipation" or "localizedDebugMenu" or "cameraIndicator"
            or "overviewIntroCollapsed" or "showMainMenuEntry" or "showOptionsEntry" or "moveWholeWindow"
            or "selectRequirePlayerControlled" or "selectRequireAwake" or "selectRequireNotDowned")
        {
            if (!bool.TryParse(field.InnerText, out _)) throw new InvalidDataException("ConfigBooleanInvalid");
        }
        else if (name is "simulationIntervalTicks" or "hardIntervalTicks")
        {
            if (!long.TryParse(field.InnerText, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
                throw new InvalidDataException("ConfigIntegerInvalid");
        }
        else if (name is "activity" or "outputVolume" or "interactionIntervalSeconds" or "volume" or "pitch" or "value")
        {
            if (!double.TryParse(field.InnerText, NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
                && !double.TryParse(field.InnerText, NumberStyles.Float, CultureInfo.CurrentCulture, out number)
                || !double.IsFinite(number))
                throw new InvalidDataException("ConfigNumberInvalid");
        }
    }

    private static void RequireAttributes(XmlElement node)
    {
        if (node.HasAttributes) throw new InvalidDataException("ConfigDocumentAttributesUnrecognized");
    }

    private static bool SameBytes(byte[] verified, byte[] read, int length)
    {
        for (int index = 0; index < length; index++) if (verified[index] != read[index]) return false;
        return true;
    }

    /// <summary>
    /// The single-pass verdict. Refusals return as soon as their shape is decided; only
    /// a recognized document requires having read to the end of what it was given.
    /// </summary>
    private static DiskState Scan(Stream input, out int diskFormat)
    {
        diskFormat = 0;
        using var reader = XmlReader.Create(input, ReaderSettings);
        // A document with no root element is not "an old root": the engine could not have produced it
        // either, and loading it failed the same way.
        if (reader.MoveToContent() != XmlNodeType.Element) return DiskState.Unparseable;
        if (reader.Depth != 0 || !Unqualified(reader, RootKey) || reader.HasAttributes) return DiskState.WrongWrapper;
        if (reader.IsEmptyElement) return DiskState.MarkerMissing;   // <SettingsBlock/> carries no settings element

        var seen = new HashSet<string>(StringComparer.Ordinal);
        int settings = 0, markers = 0, namesakes = 0;
        while (true)
        {
            if (!reader.Read()) return DiskState.Unparseable;   // the root never closed: truncated tail
            switch (reader.NodeType)
            {
                case XmlNodeType.Element:
                    if (reader.Depth == 1)
                    {
                        if (settings != 0 || !Unqualified(reader, SettingsKey)) return DiskState.WrongWrapper;
                        if (reader.HasAttributes && (reader.AttributeCount != 1 || reader["Class"] != SettingsClass))
                            return DiskState.WrongWrapper;
                        settings = 1;
                        break;
                    }
                    if (settings == 0) return DiskState.WrongWrapper;   // content wrapped at another level
                    if (reader.Depth == 2)
                    {
                        if (reader.NamespaceURI.Length != 0 || (reader.Name != "enabled" && Array.IndexOf(V1Fields, reader.Name) < 0))
                            return DiskState.UnknownField;
                        if (!seen.Add(reader.Name))
                            return reader.Name == MarkerKey ? DiskState.MarkerAmbiguous : DiskState.UnknownField;
                        if (reader.Name == MarkerKey)
                        {
                            namesakes++;   // the loader would consume a scalar at exactly this depth
                            markers++;
                            if (!int.TryParse(ReadScalar(reader), NumberStyles.Integer, CultureInfo.InvariantCulture, out diskFormat))
                                return DiskState.MarkerInvalid;
                            if (diskFormat is not (Legacy or Supported))
                                return diskFormat > Supported ? DiskState.Future : DiskState.Older;
                        }
                        else if (reader.Name == "enabled")
                        {
                            if (!bool.TryParse(ReadScalar(reader), out _)) return DiskState.InvalidSwitch;
                        }
                        else if ((reader.Name is "audioMode" or "useFallbackTable") && ReadScalar(reader) == null)
                            return DiskState.UnknownField;
                        break;
                    }
                    // Deeper than a field is that field's own content, except a second discriminator:
                    // the loader never reads it there, and this build could not put it back.
                    if (reader.LocalName == MarkerKey) namesakes++;
                    break;

                case XmlNodeType.Text:
                case XmlNodeType.CDATA:
                case XmlNodeType.Entity:
                case XmlNodeType.EntityReference:
                case XmlNodeType.SignificantWhitespace:
                case XmlNodeType.ProcessingInstruction:
                    if (settings == 0 || reader.Depth <= 1) return DiskState.WrongWrapper;
                    if (reader.Depth == 2) return DiskState.UnknownField;
                    break;

                case XmlNodeType.EndElement when reader.Depth == 0:
                    // The root closed. Everything after it must still be read: only markup a loader
                    // ignores may follow, and what it was given must actually end there.
                    while (reader.Read())
                        if (reader.NodeType is not (XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace
                            or XmlNodeType.Comment or XmlNodeType.ProcessingInstruction))
                            return DiskState.Unparseable;
                    if (settings == 0) return DiskState.MarkerMissing;
                    if (markers == 0) return namesakes > 0 ? DiskState.MarkerAmbiguous : DiskState.MarkerMissing;
                    if (namesakes != 1) return DiskState.MarkerAmbiguous;
                    if (diskFormat == Legacy)
                        return seen.Contains("enabled") ? DiskState.UnknownField : DiskState.Legacy;
                    if (seen.Contains("audioMode") || seen.Contains("useFallbackTable")) return DiskState.UnknownField;
                    return seen.Contains("enabled") ? DiskState.Current : DiskState.InvalidSwitch;

                case XmlNodeType.EndElement:
                    break;   // closing a field or a nested node: the vocabulary test already ran on it
            }
        }
    }

    /// <summary>
    /// Reads a scalar's own text and leaves the reader on its end tag, so an immediately
    /// following duplicate is still seen by the caller. Any nested node inside it makes it something
    /// other than the scalar the loader consumes.
    /// </summary>
    private static string? ReadScalar(XmlReader reader)
    {
        if (reader.HasAttributes) return null;
        if (reader.IsEmptyElement) return "";
        var text = new StringBuilder();
        while (reader.Read())
        {
            switch (reader.NodeType)
            {
                case XmlNodeType.Text:
                case XmlNodeType.CDATA:
                    text.Append(reader.Value);
                    break;
                case XmlNodeType.EndElement:
                    return text.ToString();
                default:
                    return null;
            }
        }
        return null;
    }

    private static bool Unqualified(XmlReader reader, string name) =>
        reader.NamespaceURI.Length == 0 && reader.Name == name;
}
