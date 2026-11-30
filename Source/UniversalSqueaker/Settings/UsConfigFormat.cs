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
/// A verdict may be reused only for the bytes it was judged from. <see cref="Sample"/> takes one short
/// open, reads a bounded file completely and probes past its end on the same handle, then closes;
/// <see cref="Judge"/> turns those immutable bytes into a verdict, so the parse can happen without a
/// file handle, a Verse member, or anything a writer has to wait for. <see cref="Matches"/> re-proves a
/// retained snapshot against the current file, element for element plus one byte past the end: content
/// that appeared behind a read never passes and is never folded into a verdict, which is why nothing is
/// hashed. Content that cannot be proven whole - above the bound, shrinking, growing, unreadable - is
/// judged by one stream pass and kept unretainable, so it is never refused for being large and never
/// reused on trust. Length and write time only rule a reuse out: with no trustworthy change token from
/// the platform, content is the only thing that authorises.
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
        "overviewIntroCollapsed", "showMainMenuEntry", "showOptionsEntry",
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
    /// A verdict plus the exact bytes it was judged from. Immutable once returned. A snapshot holding no
    /// bytes and no proved absence (unreadable content, a document above the bound, or a file that grew
    /// behind the read) states a verdict that cannot be reused, which forces the next look to be a real
    /// one instead of trust in a name.
    /// </summary>
    internal sealed class Snapshot
    {
        internal readonly DiskState State;
        internal readonly int Format;
        internal readonly byte[]? Bytes;
        internal readonly long Length;
        internal readonly DateTime Written;
        internal readonly bool Absent;

        internal Snapshot(DiskState state, int format, byte[]? bytes, long length, DateTime written, bool absent)
        {
            State = state; Format = format; Bytes = bytes; Length = length; Written = written; Absent = absent;
        }

        internal bool Reusable => Absent || Bytes != null;
    }

    // Immutable and shared; every inspection creates its own reader over its own buffer or stream.
    private static readonly XmlReaderSettings ReaderSettings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
        IgnoreComments = true, IgnoreWhitespace = true, CloseInput = false
    };

    /// <summary>
    /// An unjudged but complete read of one bounded file, taken by the only thread that touches the disk:
    /// proven whole bytes, or a proved absence, plus the metadata that may only rule a reuse out.
    /// </summary>
    internal sealed class Content
    {
        internal readonly byte[]? Bytes;
        internal readonly long Length;
        internal readonly DateTime Written;
        internal readonly bool Absent;

        internal Content(byte[]? bytes, long length, DateTime written, bool absent)
        {
            Bytes = bytes; Length = length; Written = written; Absent = absent;
        }
    }

    /// <summary>
    /// One short open, a complete bounded read, an end-of-file probe on the same handle, and the handle is
    /// closed - no parse, so nothing is left running and no verdict is older than the bytes it came from.
    /// Null means there is nothing to pre-warm with: a document above the bound, a read that shrank or was
    /// appended behind it, or any access failure. A caller must then judge the file itself, never reuse an
    /// older answer.
    /// </summary>
    internal static Content? Sample(string target)
    {
        try
        {
            using var file = Share(target);
            long length = file.Length;
            if (length > CacheBound) return null;
            var bytes = new byte[checked((int)length)];
            if (!Fill(file, bytes)) return null;
            if (file.ReadByte() >= 0) return null;   // appended while reading: no whole file was seen
            return new Content(bytes, length, File.GetLastWriteTimeUtc(target), false);
        }
        catch (FileNotFoundException) { return new Content(null, 0, default, true); }
        catch (DirectoryNotFoundException) { return new Content(null, 0, default, true); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException or System.Security.SecurityException)
        { return null; }
    }

    /// <summary>
    /// Judges content that was already proven whole. Runs on a memory buffer only, so it can be done off
    /// the main thread without a file handle, a Verse member, or anything to coordinate with a writer.
    /// </summary>
    internal static Snapshot Judge(Content content)
    {
        if (content.Absent) return new Snapshot(DiskState.NewFile, 0, null, 0, default, true);
        var bytes = content.Bytes!;
        DiskState state;
        int format;
        using (var buffer = new MemoryStream(bytes, 0, bytes.Length, false, false))
            state = Scan(buffer, out format);   // buffer end == file end, proved by Sample
        return new Snapshot(state, format, bytes, content.Length, content.Written, false);
    }

    private static FileStream Share(string target) =>
        new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    private static bool Fill(FileStream file, byte[] bytes)
    {
        int filled = 0;
        while (filled < bytes.Length)
        {
            int read = file.Read(bytes, filled, bytes.Length - filled);
            if (read <= 0) break;
            filled += read;
        }
        return filled == bytes.Length;
    }

    /// <summary>
    /// Full inspection of what is on disk: one open, one forward pass, and a check that the read really
    /// reached the end of the file. Only a pass that can say so retains content for reuse; a document
    /// above the bound, or one that grew behind the read, is still judged on the stream and simply never
    /// reusable - it is never refused for being large.
    /// </summary>
    internal static Snapshot Inspect(string target)
    {
        var proven = Sample(target);
        if (proven != null) return Judge(proven);
        try
        {
            // File.Exists also returns false for some access failures. Only an actual missing-file
            // outcome from the open permits a first write.
            using var file = Share(target);
            long length = file.Length;
            var written = File.GetLastWriteTimeUtc(target);
            // Sample declined: the document is above the bound, or its content would not stay whole under
            // us. Judge the current stream without retaining anything - a document being appended only
            // ever loses the reuse, and this transaction re-proves itself at the replace boundary.
            file.Seek(0, SeekOrigin.Begin);
            DiskState state = Scan(file, out int format);
            return new Snapshot(state, format, null, length, written, false);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or XmlException
            or ArgumentException or NotSupportedException or System.Security.SecurityException)
        { return new Snapshot(DiskState.Unparseable, 0, null, 0, default, false); }
    }

    /// <summary>
    /// Whether the file is still the exact content <paramref name="verified"/> was judged from. Length
    /// and write time only rule a reuse out; the positive answer is a byte-for-byte comparison of the
    /// whole retained content followed by one more read, so bytes that appeared behind it lose. The
    /// caller supplies <paramref name="scratch"/> so a small document costs no per-call allocation.
    /// </summary>
    internal static bool Matches(Snapshot? verified, string target, byte[] scratch)
    {
        if (verified == null || !verified.Reusable) return false;
        if (verified.Absent) return GenuinelyAbsent(target);
        var content = verified.Bytes!;
        try
        {
            var info = new FileInfo(target);
            if (!info.Exists || info.Length != verified.Length || info.LastWriteTimeUtc != verified.Written)
                return false;
            using var file = Share(target);
            if (file.Length != content.LongLength) return false;
            int offset = 0;
            while (offset < content.Length)
            {
                int want = Math.Min(scratch.Length, content.Length - offset);
                int read = 0;
                while (read < want)
                {
                    int step = file.Read(scratch, read, want - read);
                    if (step <= 0) break;
                    read += step;
                }
                if (read != want) return false;
                for (int index = 0; index < want; index++)
                    if (scratch[index] != content[offset + index]) return false;
                offset += want;
            }
            return file.ReadByte() < 0;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException or System.Security.SecurityException)
        { return false; }   // unprovable: the caller re-inspects, and a false answer only costs a pass
    }

    /// <summary>Absence as a proved fact: only the two not-found outcomes of a real open say so.</summary>
    private static bool GenuinelyAbsent(string target)
    {
        try
        {
            using var file = Share(target);
            return false;
        }
        catch (FileNotFoundException) { return true; }
        catch (DirectoryNotFoundException) { return true; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException or System.Security.SecurityException)
        { return false; }   // an inaccessible path is not an absent one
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
