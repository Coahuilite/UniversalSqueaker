using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Verse;

namespace UniversalSqueaker.Hosting;

internal sealed record Requirement(Version Minimum, Version MaximumExclusive)
{
    internal bool Allows(Version version) => Minimum <= version && version < MaximumExclusive;
    public override string ToString() => $"[{Minimum},{MaximumExclusive})";
}

internal sealed record FrameworkImage(string PackageId, Version Version, DateTime BuildTimeUtc,
    string Digest, byte[] Bytes);

// Only Verse's mounted directories participate. The two manifest sections are independent:
// a rejected offer must never erase a valid demand, including a demand from a losing carrier.
internal sealed class FrameworkManifest
{
    internal const string FrameworkName = "UniversalSqueaker.Framework";
    internal const string BootstrapName = "UniversalSqueaker.Bootstrap";
    private const string Target = "RimWorld17", Protocol = "1";
    private const string Timestamp = "yyyy-MM-dd'T'HH:mm:ss'Z'";
    internal Requirement? Demand { get; private set; }
    internal FrameworkImage? Offer { get; private set; }
    internal string DemandFailure { get; private set; } = "";
    internal bool Present { get; private set; }

    // Keep only admission inputs for a play-data reload, never a second copy of the image.
    internal readonly record struct Identity(bool Present, Requirement? Demand, string Failure,
        string? Digest, DateTime? BuildTimeUtc);
    internal Identity Verified => new(Present, Demand, DemandFailure, Offer?.Digest, Offer?.BuildTimeUtc);

    internal static FrameworkManifest Read(ModContentPack mod, string id)
    {
        var result = new FrameworkManifest();
        var demands = new List<XElement>();
        var offers = new List<(XElement Element, string Folder)>();
        foreach (var folder in mod.foldersToLoadDescendingOrder.Distinct(StringComparer.Ordinal))
        {
            var directory = Path.Combine(folder, "UsFramework");
            var path = Path.Combine(directory, "Manifest.xml");
            if (!File.Exists(path)) continue;
            result.Present = true;
            try
            {
                using var stream = new MemoryStream(ReadBounded(path, 64 * 1024), false);
                using var reader = XmlReader.Create(stream, new XmlReaderSettings
                    { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, IgnoreComments = true, IgnoreWhitespace = true });
                var root = XElement.Load(reader);
                if (root.Name != "UsFramework" || root.HasAttributes ||
                    root.Nodes().Any(n => n is not XElement x || x.Name != "Requirement" && x.Name != "Candidate"))
                    throw new InvalidDataException("InvalidManifestEnvelope");
                demands.AddRange(root.Elements("Requirement"));
                foreach (var offer in root.Elements("Candidate")) offers.Add((offer, directory));
            }
            catch (Exception error) when (InputError(error))
            {
                result.DemandFailure = "InvalidManifest";
                UsLocatorEntry.Report(1, $"package={id} manifest=Rejected reason={Reason(error)}");
                return result;
            }
        }
        if (!result.Present) return result;
        if (demands.Count == 1)
        {
            try
            {
                var declaration = demands[0];
                Fields(declaration, "packageId", "target", "protocol", "min", "maxExclusive");
                if (!string.Equals(Value(declaration, "packageId"), id, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("PackageIdentityMismatch");
                var min = Release(Value(declaration, "min"));
                var max = Release(Value(declaration, "maxExclusive"));
                if (min >= max) throw new InvalidDataException("EmptyVersionRange");
                result.Demand = new Requirement(min, max);
            }
            catch (Exception error) when (InputError(error)) { result.DemandFailure = Reason(error); }
        }
        else if (demands.Count > 1) result.DemandFailure = "DuplicateRequirement";
        else if (offers.Count == 0) result.DemandFailure = "MissingRequirement";

        if (offers.Count == 1)
        {
            try { result.Offer = Authenticate(id, offers[0].Element, offers[0].Folder); }
            catch (Exception error) when (InputError(error))
            {
                UsLocatorEntry.Report(1, $"package={id} candidate=Rejected reason={Reason(error)}");
            }
        }
        else if (offers.Count > 1) UsLocatorEntry.Report(1, $"package={id} candidate=Rejected reason=DuplicateCandidate");
        return result;
    }

    private static bool InputError(Exception error) => error is InvalidDataException or XmlException or IOException
        or UnauthorizedAccessException or CryptographicException or FormatException or ArgumentException
        or BadImageFormatException or InvalidOperationException or NotSupportedException or System.Security.SecurityException;

    private static string Reason(Exception error) => error is InvalidDataException ? error.Message : error.GetType().Name;

    private static string Value(XElement node, string name) =>
        node.Attribute(name)?.Value ?? throw new InvalidDataException("MissingField:" + name);

    private static void Fields(XElement node, params string[] names)
    {
        if (node.Nodes().Any() || node.Attributes().Count() != names.Length || names.Any(key => node.Attribute(key) == null))
            throw new InvalidDataException("InvalidFields");
        if (Value(node, "target") != Target) throw new InvalidDataException("UnsupportedTarget");
        if (Value(node, "protocol") != Protocol) throw new InvalidDataException("UnsupportedProtocol");
    }

    private static Version Release(string text)
    {
        if (!Version.TryParse(text, out var value) || value.Build < 0 || value.Revision >= 0 || value.ToString() != text)
            throw new InvalidDataException("InvalidReleaseVersion");
        return value;
    }

    private static byte[] ReadBounded(string path, int limit)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var length = file.Length;
        if (length <= 0 || length > limit) throw new InvalidDataException("InvalidFileLength");
        var bytes = new byte[(int)length];
        file.ReadExactly(bytes);
        if (file.ReadByte() != -1) throw new InvalidDataException("FileChanged");
        return bytes;
    }

    private static FrameworkImage Authenticate(string id, XElement node, string folder)
    {
        Fields(node, "target", "protocol", "version", "buildTimeUtc", "keyId", "sha256", "signature");
        var text = Value(node, "version");
        var version = Release(text);
        var time = Value(node, "buildTimeUtc");
        if (!DateTime.TryParseExact(time, Timestamp, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var utc))
            throw new InvalidDataException("InvalidBuildTime");
        var key = Value(node, "keyId");
        var digest = Value(node, "sha256");
        if (digest.Length != 64 || !digest.All(char.IsAsciiHexDigitLower))
            throw new InvalidDataException("InvalidDigest");
        var signed = Encoding.UTF8.GetBytes($"UniversalSqueaker.Framework/1\n{Target}\n{Protocol}\n{text}\n{time}\n{key}\n{digest}\n");
        VerifySignature(key, signed, Value(node, "signature"));

        // The exact bytes hashed here travel to LoadFromStream. Never reopen the selected file.
        var bytes = ReadBounded(Path.Combine(folder, FrameworkName + ".dll"), 64 * 1024 * 1024);
        if (Convert.ToHexStringLower(SHA256.HashData(bytes)) != digest)
            throw new InvalidDataException("DigestMismatch");
        using var stream = new MemoryStream(bytes, false);
        using var pe = new PEReader(stream);
        var metadata = pe.GetMetadataReader();
        var definition = metadata.GetAssemblyDefinition();
        if (metadata.GetString(definition.Name) != FrameworkName ||
            definition.Version != new Version(version.Major, version.Minor, version.Build, 0))
            throw new InvalidDataException("FrameworkIdentityMismatch");
        var references = metadata.AssemblyReferences.Select(metadata.GetAssemblyReference)
            .Where(x => metadata.GetString(x.Name) == BootstrapName).ToArray();
        if (references.Length != 1 || references[0].Version != typeof(UsHost).Assembly.GetName().Version)
            throw new InvalidDataException("BootstrapReferenceMismatch");
        return new FrameworkImage(id, version, utc, digest, bytes);
    }

    private const string MetadataPrefix = "US.";
    private static readonly string[] TrustFields = { "TrustChannel", "PrimarySpki", "BackupSpki" };

    internal static string Stamp(string name) => typeof(UsHost).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .Where(x => x.Key == MetadataPrefix + name).Select(x => x.Value).ToArray() is [string value] ? value : "";

    // A second discovery copy can be unified by the default load context before Attach.
    // Inspect its metadata without loading it. The signed key ID makes the two roles distinct.
    internal static string? BootstrapConflict(string path)
    {
        try
        {
            using var file = File.OpenRead(path);
            using var pe = new PEReader(file);
            var metadata = pe.GetMetadataReader();
            var definition = metadata.GetAssemblyDefinition();
            if (definition.GetAssemblyName().FullName != typeof(UsHost).Assembly.FullName)
                return "BootstrapIdentityConflict";
            var expected = TrustFields.ToDictionary(k => k, Stamp, StringComparer.Ordinal);
            foreach (var handle in definition.GetCustomAttributes())
            {
                var attribute = metadata.GetCustomAttribute(handle);
                if (attribute.Constructor.Kind != HandleKind.MemberReference) continue;
                var constructor = metadata.GetMemberReference((MemberReferenceHandle)attribute.Constructor);
                if (constructor.Parent.Kind != HandleKind.TypeReference) continue;
                var type = metadata.GetTypeReference((TypeReferenceHandle)constructor.Parent);
                if (!metadata.StringComparer.Equals(type.Namespace, "System.Reflection") ||
                    !metadata.StringComparer.Equals(type.Name, nameof(AssemblyMetadataAttribute))) continue;
                var data = metadata.GetBlobReader(attribute.Value);
                if (data.ReadUInt16() != 1) return "BootstrapTrustConflict";
                var key = data.ReadSerializedString();
                if (key == null || !key.StartsWith(MetadataPrefix, StringComparison.Ordinal)) continue;
                string field = key[MetadataPrefix.Length..];
                if (!TrustFields.Contains(field, StringComparer.Ordinal)) continue;
                if (!expected.Remove(field, out var value) || value.Length == 0 || data.ReadSerializedString() != value ||
                    data.ReadUInt16() != 0 || data.RemainingBytes != 0) return "BootstrapTrustConflict";
            }
            return expected.Count == 0 ? null : "BootstrapTrustConflict";
        }
        catch (Exception error) when (InputError(error)) { return "BootstrapIdentityConflict"; }
    }

    private static byte[] CanonicalBase64(string value)
    {
        var bytes = Convert.FromBase64String(value);
        if (Convert.ToBase64String(bytes) != value) throw new InvalidDataException("NoncanonicalBase64");
        return bytes;
    }

    private static void VerifySignature(string key, byte[] signed, string signatureText)
    {
        string primary = Stamp("PrimarySpki"), backup = Stamp("BackupSpki");
        if (Stamp("TrustChannel") is not ("development" or "release") || primary.Length == 0 ||
            backup.Length == 0 || primary == backup) throw new InvalidDataException("TrustUnavailable");
        var publicKey = CanonicalBase64(key switch
        {
            "primary" => primary,
            "backup" => backup,
            _ => throw new InvalidDataException("UnknownSigningKey")
        });
        using var verifier = ECDsa.Create();
        verifier.ImportSubjectPublicKeyInfo(publicKey, out int read);
        if (read != publicKey.Length ||
            verifier.ExportParameters(false).Curve.Oid.Value != ECCurve.NamedCurves.nistP256.Oid.Value)
            throw new InvalidDataException("InvalidSigningKey");
        var signature = CanonicalBase64(signatureText);
        if (signature.Length != 64 || !verifier.VerifyData(signed, signature, HashAlgorithmName.SHA256,
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
            throw new InvalidDataException("InvalidSignature");
    }
}
