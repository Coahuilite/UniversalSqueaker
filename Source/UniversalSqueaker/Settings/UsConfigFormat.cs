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
/// A verdict may be reused only for the bytes it was judged from, so the caller keeps what
/// <see cref="Prove"/> returns: one read-only open that reads a bounded file completely, probes one byte
/// past its end on the same handle, and compares. Equal bytes means the same document and no XML is
/// parsed at all; different content is judged from that one buffer, once. Content that cannot be proven
/// whole - above the bound, shrinking, growing, unreadable - is judged by a single stream pass and kept
/// unretainable, so a large document is never refused for being large and never reused on trust. The
/// handle is always closed on return, so no observation of ours can collide with a physical write, and
/// nothing is hashed: a length the file already reported may rule a reuse out, but only content decides.
/// </summary>
internal static class UsConfigFormat
{
    /// <summary>The discriminator key. <c>GameSettings.ExposeData</c> names it; nothing else does.</summary>
    internal const string MarkerKey = "responseConfigurationFormat";
    /// <summary>The only document format this build produces. A protection change never raises it.</summary>
    internal const int Supported = 1;
    // The document element Verse LoadedModManager.WriteModSettings opens, and the element Scribe_Deep
    // wraps the settings object in: the two shapes both of US's writers reproduce.
    internal const string RootKey = "SettingsBlock";
    internal const string SettingsKey = "ModSettings";
    // Persisted v1 identity, not a type lookup or a dynamically selected serializer.
    private const string SettingsClass = "UniversalSqueaker.GameSettings";
    /// <summary>
    /// Largest document whose verified bytes are kept for a later byte-for-byte re-proof. Above it the
    /// verdict is returned and honoured as usual, it simply cannot be reused without a fresh pass.
    /// </summary>
    internal const int CacheBound = 256 * 1024;
    /// <summary>
    /// Every label a v1 settings element may carry, exactly as <c>GameSettings.ExposeData</c> writes it
    /// (that partial class is the same write area, so the two lists move together). A direct child
    /// outside it is content the v1 writer would silently drop, so the document is refused instead.
    /// Nodes deeper than a known field are that field's own round-trip and are not judged here.
    /// </summary>
    private static readonly string[] V1Fields =
    {
        MarkerKey, "audioMode", "outputVolume", "activity", "talkingFrequency", "distancePreset",
        "outputDistance", "eggParticipation", "behaviorSources", "audioSelections", "playerResponses",
        "localizedDebugMenu", "cameraIndicator", "diagnosticLogging", "appearanceSwatch",
        "overviewIntroCollapsed", "showMainMenuEntry", "showOptionsEntry", "moveWholeWindow",
    };

    internal enum DiskState
    {
        NewFile,          // the open proved FileNotFoundException/DirectoryNotFoundException
        Current,          // one understood discriminator, equal to the supported format
        Future,           // discriminator above the supported format: a newer build owns this document
        Older,            // discriminator below the supported format: no unattended replay rule exists
        MarkerMissing,    // parsed to the end, but no discriminator as a direct field: not a migration entry
        MarkerInvalid,    // discriminator present, but not an integer
        MarkerAmbiguous,  // more than one discriminator, or one at a level the loader would not read
        UnknownField,     // a settings field this build neither reads nor writes
        WrongWrapper,     // unexpected document element, or content beside the settings element
        Unparseable,      // damaged, truncated, locked or otherwise unreadable bytes
    }

    internal static bool AllowsRewrite(DiskState state) => state is DiskState.NewFile or DiskState.Current;

    /// <summary>
    /// Whether a refusal describes a momentary condition rather than a fact about the document. Damaged
    /// or unreadable bytes may be a save caught mid-flight, so only that class may stay retryable on a
    /// bounded backoff; every other refusal is settled for these bytes.
    /// </summary>
    internal static bool IsMomentary(DiskState state) => state == DiskState.Unparseable;

    /// <summary>Fixed reason codes only: no local path, no exception text, no player content.</summary>
    internal static string Reason(DiskState state, int diskFormat) => state switch
    {
        DiskState.NewFile or DiskState.Current => "",
        DiskState.Future => "ConfigFormatFuture:" + diskFormat.ToString(CultureInfo.InvariantCulture),
        DiskState.Older => "ConfigFormatOlder:" + diskFormat.ToString(CultureInfo.InvariantCulture),
        DiskState.MarkerMissing => "ConfigFormatMarkerMissing",
        DiskState.MarkerInvalid => "ConfigFormatMarkerInvalid",
        DiskState.MarkerAmbiguous => "ConfigFormatMarkerAmbiguous",
        DiskState.UnknownField => "ConfigDocumentFieldUnrecognized",
        DiskState.WrongWrapper => "ConfigDocumentWrapperUnrecognized",
        _ => "ConfigDocumentUnreadable",
    };

    /// <summary>
    /// A verdict plus the exact proven-whole bytes it was judged from. Immutable once returned: stale
    /// metadata can never be paired with unverified bytes, because only <see cref="Prove"/> creates one,
    /// from a read whose end it checked on the same handle. No retained bytes (above the
    /// bound, changed shape, unreadable) means the verdict is honest but cannot be reused.
    /// </summary>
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

    /// <summary>
    /// The one disk-facing entry: a single read-only open that both proves what is on disk and re-warms
    /// the caller's cache, so a write never has to read the file twice and no second pass is needed to
    /// know what it is replacing. Small content is read completely and its end is checked on the same
    /// handle: equal to what the caller last verified means the earlier verdict still stands and no XML
    /// is parsed at all; different content is judged from that one buffer, parsed once. Length is the free
    /// prune the handle already gives us - equal length and an untouched timestamp never authorise
    /// anything by themselves, because the comparison is what decides. A document above the bound, or one
    /// that shrank or grew while being read, is judged by one forward pass on the stream and simply is not
    /// retainable: it stays writable and is re-proven next time rather than refused for being large.
    /// Nothing here is left open when it returns, so no later write can collide with this handle.
    /// </summary>
    internal static Snapshot Prove(string target, Snapshot? previous, ref byte[] scratch)
        => Read(target, previous, ref scratch, primeOnly: false)!;

    internal static Snapshot? Prime(string target, ref byte[] scratch)
        => Read(target, null, ref scratch, primeOnly: true);

    /// <summary>The committing writer must retain the exact complete document, including large
    /// documents that the optional read-verdict cache does not retain.</summary>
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

    // Return the optional type marker so a whole-document write preserves the original
    // wrapper. Never resolve a type from player-provided text.
    internal static string? ValidateAndReadSettingsClass(Snapshot snapshot)
    {
        if (snapshot.State != DiskState.Current || snapshot.Bytes == null)
            throw new InvalidDataException("ConfigDocumentNotProven");
        var document = new XmlDocument { XmlResolver = null };
        using var input = new MemoryStream(snapshot.Bytes, false);
        using var reader = XmlReader.Create(input, ReaderSettings);
        document.Load(reader);
        var root = document.DocumentElement!;
        RequireAttributes(root);
        var settings = root[SettingsKey]!;
        // Verse writes through ModSettings, while the split reader already knows the
        // concrete GameSettings type. Consume only that exact marker on this validation
        // copy. RequireFields still rejects every other attribute, including siblings.
        var marker = settings.GetAttributeNode("Class");
        if (marker != null && marker.Value == SettingsClass)
            settings.RemoveAttributeNode(marker);
        RequireFields(settings, V1Fields, field =>
        {
            if (field.Name == "audioSelections") RequireList(field, row => RequireFields(row, SelectionFields,
                value => { if (value.Name == "enabledPackKeys") RequireList(value, RequireScalar); else RequireScalar(value); }));
            else if (field.Name == "playerResponses") RequireList(field, row => RequireFields(row, TuningFields,
                value =>
                {
                    if (value.Name == "responses") RequireList(value, item => RequireFields(item, ResponseFields, RequireScalar));
                    else if (value.Name == "responseParameters") RequireList(value, item => RequireFields(item, ParameterFields, RequireScalar));
                    else RequireScalar(value);
                }));
            else RequireScalar(field);
        });
        return marker?.Value;
    }

    private static void RequireFields(XmlElement node, string[] fields, Action<XmlElement> visit)
    {
        RequireAttributes(node);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (XmlNode child in node.ChildNodes)
        {
            if (child is not XmlElement field || field.NamespaceURI.Length != 0
                || Array.IndexOf(fields, field.Name) < 0 || !seen.Add(field.Name))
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
    }

    private static void RequireAttributes(XmlElement node)
    {
        if (node.HasAttributes) throw new InvalidDataException("ConfigDocumentAttributesUnrecognized");
    }

    private static Snapshot? Read(string target, Snapshot? previous, ref byte[] scratch, bool primeOnly)
    {
        try
        {
            using var file = new FileStream(target, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            long length = file.Length;
            if (length > CacheBound) return primeOnly ? null : StreamPass(file);
            int size = checked((int)length);
            if (scratch.Length < size) scratch = new byte[size];
            int filled = 0;
            while (filled < size)
            {
                int read = file.Read(scratch, filled, size - filled);
                if (read <= 0) break;
                filled += read;
            }
            if (filled != size || file.ReadByte() >= 0)
                return primeOnly ? null : StreamPass(file);   // changed shape; never cache the prefix
            if (previous?.Bytes is byte[] before && before.LongLength == length && SameBytes(before, scratch, size))
                return previous;                   // same bytes: same verdict, zero XML
            var retained = new byte[size];
            Array.Copy(scratch, retained, size);
            DiskState state;
            int format;
            using (var buffer = new MemoryStream(retained, 0, size, false, false))
                state = Scan(buffer, out format);   // buffer end == file end, proved above
            return new Snapshot(state, format, retained);
        }
        catch (FileNotFoundException) { return new Snapshot(DiskState.NewFile, 0, null); }
        catch (DirectoryNotFoundException) { return new Snapshot(DiskState.NewFile, 0, null); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or XmlException
            or ArgumentException or NotSupportedException or System.Security.SecurityException)
        { return new Snapshot(DiskState.Unparseable, 0, null); }
    }

    /// <summary>One forward pass over the live stream, with no content retained. The handle sits at an
    /// unknown position after a partial read, so the pass starts from the beginning again.</summary>
    private static Snapshot StreamPass(FileStream file)
    {
        file.Seek(0, SeekOrigin.Begin);
        DiskState state = Scan(file, out int format);
        return new Snapshot(state, format, null);
    }

    private static bool SameBytes(byte[] verified, byte[] read, int length)
    {
        for (int index = 0; index < length; index++) if (verified[index] != read[index]) return false;
        return true;
    }

    /// <summary>
    /// The single-pass verdict. Refusals return as soon as their shape is decided; only
    /// <see cref="DiskState.Current"/> requires having read to the end of what it was given.
    /// </summary>
    private static DiskState Scan(Stream input, out int diskFormat)
    {
        diskFormat = 0;
        using var reader = XmlReader.Create(input, ReaderSettings);
        // A document with no root element is not "an old root": the engine could not have produced it
        // either, and loading it failed the same way.
        if (reader.MoveToContent() != XmlNodeType.Element) return DiskState.Unparseable;
        if (reader.Depth != 0 || !Unqualified(reader, RootKey)) return DiskState.WrongWrapper;
        if (reader.IsEmptyElement) return DiskState.MarkerMissing;   // <SettingsBlock/> carries no settings element

        HashSet<string>? seen = null;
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
                        settings = 1;
                        break;
                    }
                    if (settings == 0) return DiskState.WrongWrapper;   // content wrapped at another level
                    if (reader.Depth == 2)
                    {
                        // A direct child must be one of the labels this build both reads and writes.
                        if (reader.NamespaceURI.Length != 0 || Array.IndexOf(V1Fields, reader.Name) < 0)
                            return DiskState.UnknownField;
                        if (reader.Name == MarkerKey)
                        {
                            namesakes++;   // the loader would consume a scalar at exactly this depth
                            seen ??= new HashSet<string>(StringComparer.Ordinal);
                            if (!seen.Add(reader.Name)) return DiskState.MarkerAmbiguous;
                            markers++;
                            if (reader.IsEmptyElement) return DiskState.MarkerInvalid;   // no text to read
                            if (!TryReadMarkerValue(reader, out int value)) return DiskState.MarkerInvalid;
                            diskFormat = value;
                            // Which document this is has been decided; whether the whole file is safe has
                            // not, so only a refusal may stop here.
                            if (value == Supported) break;
                            return value > Supported ? DiskState.Future : DiskState.Older;
                        }
                        seen ??= new HashSet<string>(StringComparer.Ordinal);
                        if (!seen.Add(reader.Name)) return DiskState.UnknownField;   // a repeated known field
                        break;                                                       // is one this writer would drop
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
                    return namesakes != 1 ? DiskState.MarkerAmbiguous : DiskState.Current;

                case XmlNodeType.EndElement:
                    break;   // closing a field or a nested node: the vocabulary test already ran on it
            }
        }
    }

    /// <summary>
    /// Reads the discriminator's own text and leaves the reader on its end tag, so an immediately
    /// following duplicate is still seen by the caller. Any nested node inside it makes it something
    /// other than the scalar the loader consumes.
    /// </summary>
    private static bool TryReadMarkerValue(XmlReader reader, out int value)
    {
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
                    return int.TryParse(text.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
                default:
                    value = 0;
                    return false;   // an element or any other node inside is not a scalar
            }
        }
        value = 0;
        return false;   // what it was given ended inside the discriminator
    }

    private static bool Unqualified(XmlReader reader, string name) =>
        reader.NamespaceURI.Length == 0 && reader.Name == name;
}
