using System;
using System.Globalization;
using System.IO;
using System.Xml;

namespace UniversalSqueaker;

/// <summary>
/// The settings document's real format identity, plus the read-only verdict about the exact physical
/// file a writer is about to replace. BCL only, so the native adapter and the linked offline checks
/// apply one rule: US may replace a file that is genuinely absent (a new install), or a whole document
/// whose wrapper, settings element, field vocabulary and single discriminator it can reproduce at its
/// supported format. Everything else - a newer discriminator, a second or misplaced one, a field this
/// build would drop, unexpected top-level content, or bytes that do not parse to the end - is refused
/// here, before any writer opens a stream, so a refusal never truncates and never writes back an
/// interpretation the file did not give.
///
/// The scan always consumes the entire document: stopping at the first legitimate marker would wave
/// through a file truncated further down, an adjacent or tail duplicate carrying another value, or
/// content wrapped at the wrong level. Absence is proved by the open itself (File.Exists is also false
/// for an inaccessible path), and there is no node, depth or size budget, so a legitimately large
/// player document stays writable.
///
/// Boundary kept separate from what this entry guarantees: nodes nested deeper than a known field, and
/// attributes this build does not re-emit, are still dropped when that field is rewritten. That is the
/// open unknown-XML/unknown-enum gap of the window, not a preservation this guard can claim, and the
/// guard does not refuse a legal v1 document for it either.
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

    /// <summary>Inspect only at a physical write, before opening or replacing the target.</summary>
    internal static DiskState Assess(string target, out int diskFormat)
    {
        diskFormat = 0;
        var document = new XmlDocument { XmlResolver = null };
        try
        {
            // File.Exists also returns false for some access failures. Only an actual missing-file
            // outcome from the open permits a first write.
            using var file = new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = XmlReader.Create(file, new XmlReaderSettings {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
                IgnoreComments = true, IgnoreWhitespace = true
            });
            document.Load(reader); // a valid marker must not excuse a truncated tail
        }
        catch (FileNotFoundException) { return DiskState.NewFile; }
        catch (DirectoryNotFoundException) { return DiskState.NewFile; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or XmlException
            or ArgumentException or NotSupportedException or System.Security.SecurityException)
        { return DiskState.Unparseable; }

        var root = document.DocumentElement;
        if (root == null || !Named(root, RootKey)) return DiskState.WrongWrapper;
        XmlElement? settings = null;
        foreach (XmlNode child in root.ChildNodes)
        {
            if (!(child is XmlElement element) || !Named(element, SettingsKey) || settings != null)
                return DiskState.WrongWrapper;
            settings = element;
        }
        if (settings == null) return DiskState.MarkerMissing;

        var seen = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
        XmlElement? marker = null;
        foreach (XmlNode child in settings.ChildNodes)
        {
            if (!(child is XmlElement field) || field.NamespaceURI.Length != 0
                || Array.IndexOf(V1Fields, field.Name) < 0) return DiskState.UnknownField;
            if (!seen.Add(field.Name))
                return field.Name == MarkerKey ? DiskState.MarkerAmbiguous : DiskState.UnknownField;
            if (field.Name == MarkerKey) marker = field;
        }
        // The load path consumes one scalar at this precise depth, never a nested or qualified namesake.
        if (settings.GetElementsByTagName(MarkerKey, "*").Count != (marker == null ? 0 : 1))
            return DiskState.MarkerAmbiguous;
        if (marker == null) return DiskState.MarkerMissing;
        foreach (XmlNode child in marker.ChildNodes)
            if (child.NodeType != XmlNodeType.Text && child.NodeType != XmlNodeType.CDATA)
                return DiskState.MarkerInvalid;
        if (!int.TryParse(marker.InnerText, NumberStyles.Integer, CultureInfo.InvariantCulture, out diskFormat))
            return DiskState.MarkerInvalid;
        return diskFormat == Supported ? DiskState.Current :
            diskFormat > Supported ? DiskState.Future : DiskState.Older;
    }

    private static bool Named(XmlElement node, string name) => node.NamespaceURI.Length == 0 && node.Name == name;
}
