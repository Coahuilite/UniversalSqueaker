using System;
using System.Collections.Generic;
using System.Xml;

namespace UniversalSqueaker.Bootstrap;

/// <summary>Why a manifest could not be read as a declaration at all. Distinct from
/// <see cref="UsOfferExclusionCode"/>, which describes a PARSEABLE declaration that does not qualify:
/// conflating the two would let "I could not read it" masquerade as "it failed a compatibility rule".</summary>
public enum UsManifestReadCode
{
    /// <summary>Parsed.</summary>
    None = 0,
    /// <summary>The file was absent at the candidate path.</summary>
    Absent = 1,
    /// <summary>Unreadable or larger than the bound, so it was not parsed.</summary>
    Unreadable = 2,
    /// <summary>Not well-formed XML, or a DTD/external entity was declared (refused, not resolved).</summary>
    Malformed = 3,
    /// <summary>The document element is not <c>UsKernelManifest</c>.</summary>
    WrongRootElement = 4,
}

/// <summary>The declared fields of one carrier manifest, exactly as written. Nothing here is validated
/// as a compatibility rule; that is UsKernelOffer.TryCreateFromDisk (internal) or TryCreateDeclared (public)'s job, so a field can only be
/// interpreted once, by the one authority that interprets it.</summary>
public sealed class UsKernelManifestDeclaration
{
    private readonly Dictionary<string, string> _values;
    private readonly List<string> _unknownElements;

    internal UsKernelManifestDeclaration(Dictionary<string, string> values, List<string> unknownElements)
    {
        _values = values;
        _unknownElements = unknownElements;
    }

    /// <summary>Empty string when the element is absent, so a caller can distinguish "absent" from a
    /// value that failed to parse only by asking the reader, never by guessing from null.</summary>
    public string Text(string elementName)
    {
        string? value;
        if (!_values.TryGetValue(elementName, out value) || value == null) return string.Empty;
        return value;
    }

    public IReadOnlyList<string> UnknownElements { get { return _unknownElements; } }

    // The candidate vocabulary. Field names come from EMBEDDED-MODE-DESIGN.md §3.2 step 3/4 verbatim
    // (locatorProtocol, rimWorldVersion, targetFramework, coreFile, kernelFile, coreSha256,
    // kernelSha256); the remaining names are this slice's proposal and are NOT frozen - there is no
    // shipped UsKernelManifest.xml sample in the repository or in any staged package yet. See
    // docs/development/bootstrap-preflight.md, "这一层还没有的东西".
    public string PackageId { get { return Text("packageId"); } }
    public string ProviderKind { get { return Text("providerKind"); } }
    public string LocatorProtocol { get { return Text("locatorProtocol"); } }
    public string RimWorldVersion { get { return Text("rimWorldVersion"); } }
    public string TargetFramework { get { return Text("targetFramework"); } }
    public string ApiEpoch { get { return Text("apiEpoch"); } }
    public string KernelVersion { get { return Text("kernelVersion"); } }
    public string CoreFile { get { return Text("coreFile"); } }
    public string KernelFile { get { return Text("kernelFile"); } }
    public string CoreSha256 { get { return Text("coreSha256"); } }
    public string KernelSha256 { get { return Text("kernelSha256"); } }
    public string AcceptedMin { get { return Text("acceptedMin"); } }
    public string AcceptedMaxExclusive { get { return Text("acceptedMaxExclusive"); } }

    /// <summary>A manifest carries its owner's own compatibility demand as well as its carrier
    /// declaration. That is a convenience, not a coupling: the probe turns it into an ordinary
    /// <see cref="UsKernelRequirement"/>, and a package with no demand, or a demand with no carrier, is
    /// legal - §3.2 step 1 keeps R and O independent.</summary>
    public bool DeclaresRequirement
    {
        get { return AcceptedMin.Length > 0 || AcceptedMaxExclusive.Length > 0; }
    }
}

/// <summary>Result of reading one manifest path.</summary>
public readonly struct UsKernelManifestRead
{
    public UsKernelManifestRead(UsManifestReadCode code, UsKernelManifestDeclaration? declaration, string detail)
    {
        Code = code;
        Declaration = declaration;
        Detail = detail;
    }

    public UsManifestReadCode Code { get; }
    public UsKernelManifestDeclaration? Declaration { get; }
    public string Detail { get; }

    public bool IsRead { get { return Code == UsManifestReadCode.None && Declaration != null; } }
}

/// <summary>Reads the declared fields of <c>UsKernel/UsKernelManifest.xml</c> and nothing else: no
/// assembly is opened, no byte outside the manifest is hashed here, and no path below the manifest's
/// own directory is followed (the confinement rule lives in <see cref="IsConfinedFileName"/>).
///
/// The vocabulary is a PROPOSAL. §3.2 step 3 names locatorProtocol, rimWorldVersion, targetFramework,
/// coreFile and kernelFile; it does not publish a schema, and no shipped 0.6.x package contains the
/// file. The reader therefore ignores unknown elements (recording them) instead of failing on them, so
/// a frozen schema can arrive without rewriting the selection rules, and an unknown element can never
/// silently change an outcome.</summary>
public static class UsKernelManifestReader
{
    public const string RootElementName = "UsKernelManifest";

    private static readonly string[] KnownElements =
    {
        "packageId", "providerKind", "locatorProtocol", "rimWorldVersion", "targetFramework",
        "apiEpoch", "kernelVersion", "coreFile", "kernelFile", "coreSha256", "kernelSha256",
        "acceptedMin", "acceptedMaxExclusive"
    };

    /// <summary>Parses the bounded manifest bytes using the same XML rules as package metadata.</summary>
    public static UsKernelManifestRead ReadFromBytes(byte[] bytes)
    {
        if (bytes == null || bytes.Length == 0) return new UsKernelManifestRead(UsManifestReadCode.Absent, null, "No manifest bytes were supplied.");
        XmlDocument document;
        try
        {
            document = UsPackageXml.Read(bytes);
        }
        catch (Exception error)
        {
            return new UsKernelManifestRead(UsManifestReadCode.Malformed, null, "Manifest is not well-formed XML: " + error.GetType().Name);
        }

        var root = document.DocumentElement;
        if (root == null || root.Name != RootElementName)
        {
            return new UsKernelManifestRead(UsManifestReadCode.WrongRootElement, null, "Root element is '" + (root == null ? string.Empty : root.Name) + "', expected " + RootElementName + ".");
        }

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var unknown = new List<string>();
        var child = root.FirstChild;
        while (child != null)
        {
            if (child.NodeType == XmlNodeType.Element)
            {
                var name = child.Name;
                var isKnown = false;
                for (var i = 0; i < KnownElements.Length; i++)
                {
                    if (string.Equals(KnownElements[i], name, StringComparison.Ordinal)) { isKnown = true; break; }
                }
                if (!isKnown)
                {
                    if (!unknown.Contains(name)) unknown.Add(name);
                }
                else if (!values.ContainsKey(name))
                {
                    // First occurrence wins, ordinal-stable regardless of document order noise; a
                    // duplicate element is recorded as unknown-vocabulary ambiguity instead.
                    values[name] = (child.InnerText ?? string.Empty).Trim();
                }
                else
                {
                    if (!unknown.Contains("duplicate:" + name)) unknown.Add("duplicate:" + name);
                }
            }
            child = child.NextSibling;
        }

        return new UsKernelManifestRead(UsManifestReadCode.None, new UsKernelManifestDeclaration(values, unknown), string.Empty);
    }

    /// <summary>§3.2 step 3's "单段禁闭文件名": the declared payload name must be one confined file
    /// name inside the manifest's own directory. Rejected forms: empty, a path separator in either
    /// convention, a drive-colon, a parent-directory reference, and any character the OS refuses in a
    /// file name. The payload is then opened ONLY as a sibling of the manifest, never through a
    /// caller-supplied path, so a hostile manifest cannot point the probe at an arbitrary file.</summary>
    public static bool IsConfinedFileName(string? rawName)
    {
        if (string.IsNullOrEmpty(rawName)) return false;
        var name = rawName!.Trim();
        if (name.Length == 0) return false;
        if (name.IndexOf('/') >= 0 || name.IndexOf('\\') >= 0) return false;
        if (name.IndexOf(':') >= 0) return false;
        if (name == "." || name == "..") return false;
        var invalid = System.IO.Path.GetInvalidFileNameChars();
        for (var i = 0; i < invalid.Length; i++)
        {
            if (name.IndexOf(invalid[i]) >= 0) return false;
        }
        return true;
    }
}

/// <summary>Parse original bytes so the XML reader, rather than a string decoder, consumes the BOM.</summary>
internal static class UsPackageXml
{
    internal static XmlDocument Read(byte[] bytes)
    {
        var document = new XmlDocument { XmlResolver = null };
        using var stream = new System.IO.MemoryStream(bytes, writable: false);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null
        });
        document.Load(reader);
        return document;
    }
}
