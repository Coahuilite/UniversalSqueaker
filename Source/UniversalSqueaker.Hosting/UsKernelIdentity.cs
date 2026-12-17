using System;
using System.Globalization;

namespace UniversalSqueaker.Hosting;

/// <summary>Preflight only. An ordering produced by offline discovery cannot start a service.</summary>
internal static class UsBootstrapLayer
{
    public const bool GrantsLoadOrBinding = false;

    /// <summary>Identifies which slice of the preflight contract these bytes implement:
    /// 1 = deterministic compatibility selection plus on-disk carrier evidence
    /// (sections 3.1-3.2 steps 1, 2, 3-partial, 4 and 5). It does NOT include the static PE/metadata
    /// parser (step 3's AssemblyDef / AssemblyRef / <c>Attach</c> MethodDef checks) nor the locator
    /// hand-over protocol (section 2.1). These are separate from the public selection-layer version.</summary>
    public const int SelectionLayerVersion = 1;

    /// <summary>Measured product identity: the <c>packageId</c> element of <c>About/About.xml</c> in
    /// this repository. Only a carrier from this package may be ranked as the official standalone
    /// (§3.2 step 4-5 tie-break), so the constant lives with the selection rule, not with a caller.</summary>
    public const string OfficialStandalonePackageId = "coahuilite.universalsqueaker";

    /// <summary>Section 1 path convention: the non-scanning kernel payload directory, below the
    /// effective per-target load folder. Keeping the names here means the probe and the future
    /// packer read one source of truth.</summary>
    public const string KernelDirectoryName = "UsKernel";
    public const string ManifestFileName = "UsKernelManifest.xml";
    public const string RequirementFileName = "UsKernelRequirement.xml";
    public const string AssembliesDirectoryName = "Assemblies";
    public const string CommonDirectoryName = "Common";
    public const string AboutDirectoryName = "About";
    public const string AboutFileName = "About.xml";
    public const string LoadFoldersFileName = "LoadFolders.xml";

    // The management entry reuses the old monolith filename. Identify it by metadata.
    public const string StandaloneAssemblyFileName = "UniversalSqueaker.dll";
    public const long DefaultMaxPayloadBytes = 64L * 1024L * 1024L;

    /// <summary>Canonical package identity: trimmed, invariant-lowercase, ordinal. §3.2 step 1
    /// deduplicates requirements "按规范小写 PackageId", and every tie-break in this assembly is
    /// ordinal, so normalization belongs at the boundary where a foreign string becomes an identity.
    /// </summary>
    public static string NormalizePackageId(string? raw)
    {
        if (raw == null || raw.Length == 0) return string.Empty;
        return raw.Trim().ToLowerInvariant();
    }

    /// <summary>A declared SHA-256 as it may be compared: trimmed, invariant-lowercase, and exactly
    /// 64 hex digits. Anything else is "no usable declaration", never a zero hash.</summary>
    public static string NormalizeSha256(string? raw)
    {
        if (raw == null || raw.Length == 0) return string.Empty;
        var value = raw.Trim().ToLowerInvariant();
        if (value.Length != 64) return string.Empty;
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            var isHex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f');
            if (!isHex) return string.Empty;
        }
        return value;
    }

    /// <summary>Lowercase hex rendering of a computed digest, the only form this layer compares or
    /// reports. No path, no assembly location and no player data ever enters these strings.</summary>
    public static string ToHexLower(byte[] digest)
    {
        if (digest == null || digest.Length == 0) return string.Empty;
        var builder = new char[digest.Length * 2];
        for (var i = 0; i < digest.Length; i++)
        {
            builder[i * 2] = HexDigit(digest[i] >> 4);
            builder[i * 2 + 1] = HexDigit(digest[i] & 15);
        }
        return new string(builder);
    }

    private static char HexDigit(int nibble)
    {
        return (char)(nibble < 10 ? '0' + nibble : 'a' + (nibble - 10));
    }

    internal static string OrdinalList(System.Collections.Generic.IEnumerable<string> values)
    {
        var text = string.Join(",", values);
        return text.Length == 0 ? "-" : text;
    }

    internal static string CanonicalVersionText(int major, int minor, int build, int revision)
    {
        return string.Format(CultureInfo.InvariantCulture, "{0}.{1}.{2}.{3}", major, minor, build, revision);
    }
}

internal enum UsRuntimeTargetKind { Unknown = 0, RimWorld17Net100 = 2 }

internal readonly struct UsRuntimeTarget : IEquatable<UsRuntimeTarget>
{
    private readonly UsRuntimeTargetKind _kind;
    private UsRuntimeTarget(UsRuntimeTargetKind kind) => _kind = kind;
    public static UsRuntimeTarget Unknown => default;
    public static UsRuntimeTarget RimWorld17 => new(UsRuntimeTargetKind.RimWorld17Net100);
    public UsRuntimeTargetKind Kind => _kind;
    public bool IsAssigned => _kind == UsRuntimeTargetKind.RimWorld17Net100;
    public string FrameworkName => IsAssigned ? "net10.0" : "unknown";
    public string GameVersionFolder => IsAssigned ? "1.7" : string.Empty;
    public int ExpectedRimWorldMajor => IsAssigned ? 1 : 0;
    public int ExpectedRimWorldMinor => IsAssigned ? 7 : 0;

    public static bool TryParseFramework(string? raw, out UsRuntimeTarget target)
    {
        target = raw?.Trim().ToLowerInvariant() is "net10.0" or ".netcoreapp,version=v10.0" or ".net,version=v10.0"
            ? RimWorld17 : Unknown;
        return target.IsAssigned;
    }

    public bool MatchesRimWorldVersion(string? raw) => IsAssigned && Version.TryParse(raw, out var version)
        && version.Major == ExpectedRimWorldMajor && version.Minor == ExpectedRimWorldMinor;

    /// <summary>Plain field equality, so the value stays a sound dictionary key. "Unknown matches
    /// nothing" is a RULE, not an equality quirk, and it is enforced where the rule belongs:
    /// <see cref="UsKernelCompatibility.Evaluate"/> refuses an unassigned axis on either side.</summary>
    public bool Equals(UsRuntimeTarget other)
    {
        return _kind == other._kind;
    }

    public override bool Equals(object? obj)
    {
        return obj is UsRuntimeTarget other && Equals(other);
    }

    public override int GetHashCode()
    {
        return (int)_kind;
    }

    public override string ToString()
    {
        return FrameworkName;
    }
}

/// <summary>Author API generation. It is independent of kernel patch and minor releases.</summary>
internal readonly struct UsApiEpoch : IEquatable<UsApiEpoch>, IComparable<UsApiEpoch>
{
    /// <summary>Guard so an arithmetic ceiling can never overflow into a smaller epoch.</summary>
    private const int MaximumDeclaredComponent = 9999;

    private readonly int _major;
    private readonly int _minor;

    private UsApiEpoch(int major, int minor)
    {
        _major = major;
        _minor = minor;
    }

    public int Major { get { return _major; } }
    public int Minor { get { return _minor; } }

    /// <summary>An all-zero epoch means "unset", never epoch 0.0: a manifest that omits the element
    /// must not take part in the epoch equality of §3.1.</summary>
    public bool IsAssigned { get { return _major != 0 || _minor != 0; } }

    /// <summary>EpochFloor(epoch) of §3.1: the first kernel version that may satisfy this epoch.</summary>
    public UsKernelVersion Floor { get { return new UsKernelVersion(_major, _minor, 0, 0); } }

    // 0.8 starts the embedded API line. Version bounds do not replace the exact API generation check.
    public UsKernelVersion Ceiling => new(_major + 1, 0, 0, 0);

    public static bool TryParse(string? raw, out UsApiEpoch epoch)
    {
        epoch = default(UsApiEpoch);
        if (raw == null || raw.Length == 0) return false;
        var text = raw.Trim();
        var parts = text.Split('.');
        if (parts.Length != 2) return false;
        int major, minor;
        if (!TryInt(parts[0], out major) || !TryInt(parts[1], out minor)) return false;
        if (major < 0 || minor < 0 || (major == 0 && minor == 0) || major > MaximumDeclaredComponent || minor > MaximumDeclaredComponent) return false;
        epoch = new UsApiEpoch(major, minor);
        return true;
    }

    private static bool TryInt(string text, out int value)
    {
        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>Epoch order for §3.2 step 5's "highest active epoch" rule.</summary>
    public int CompareTo(UsApiEpoch other)
    {
        if (_major != other._major) return _major < other._major ? -1 : 1;
        if (_minor != other._minor) return _minor < other._minor ? -1 : 1;
        return 0;
    }

    public bool Equals(UsApiEpoch other)
    {
        return _major == other._major && _minor == other._minor;
    }

    public override bool Equals(object? obj)
    {
        return obj is UsApiEpoch other && Equals(other);
    }

    public override int GetHashCode()
    {
        return _major * 100000 + _minor;
    }

    public override string ToString()
    {
        return string.Format(CultureInfo.InvariantCulture, "{0}.{1}", _major, _minor);
    }
}

/// <summary>A kernel version as a fixed four-part ordinal value. Comparing <see cref="Version"/>
/// directly would be wrong here: <c>Version</c> treats an omitted part as -1 and sorts it BEFORE a
/// defined one, so "0.8" and "0.8.0" would be different sort keys while being the same carrier, and
/// §3.2 step 4's hash-conflict grouping depends on "0.8", "0.8.0" and "0.8.0.0" landing in ONE group.
/// Missing parts are therefore normalized to zero, and every comparison and every group key uses the
/// canonical four-part text.</summary>
internal readonly struct UsKernelVersion : IEquatable<UsKernelVersion>, IComparable<UsKernelVersion>
{
    private readonly int _major;
    private readonly int _minor;
    private readonly int _build;
    private readonly int _revision;

    internal UsKernelVersion(int major, int minor, int build, int revision)
    {
        _major = major;
        _minor = minor;
        _build = build;
        _revision = revision;
    }

    public int Major { get { return _major; } }
    public int Minor { get { return _minor; } }
    public int Build { get { return _build; } }
    public int Revision { get { return _revision; } }

    /// <summary>0.0.0.0 is "unset", never a candidate version.</summary>
    public bool IsAssigned { get { return _major != 0 || _minor != 0 || _build != 0 || _revision != 0; } }

    public static bool TryParse(string? raw, out UsKernelVersion version)
    {
        version = default(UsKernelVersion);
        if (raw == null || raw.Length == 0) return false;
        Version? parsed;
        if (!Version.TryParse(raw.Trim(), out parsed) || parsed == null) return false;
        version = FromSystemVersion(parsed);
        return version.IsAssigned;
    }

    public static UsKernelVersion FromSystemVersion(Version version)
    {
        if (version == null) return default(UsKernelVersion);
        return new UsKernelVersion(
            version.Major < 0 ? 0 : version.Major,
            version.Minor < 0 ? 0 : version.Minor,
            version.Build < 0 ? 0 : version.Build,
            version.Revision < 0 ? 0 : version.Revision);
    }

    public int CompareTo(UsKernelVersion other)
    {
        if (_major != other._major) return _major < other._major ? -1 : 1;
        if (_minor != other._minor) return _minor < other._minor ? -1 : 1;
        if (_build != other._build) return _build < other._build ? -1 : 1;
        if (_revision != other._revision) return _revision < other._revision ? -1 : 1;
        return 0;
    }

    public bool Equals(UsKernelVersion other)
    {
        return CompareTo(other) == 0;
    }

    public override bool Equals(object? obj)
    {
        return obj is UsKernelVersion other && Equals(other);
    }

    public override int GetHashCode()
    {
        return ((_major * 397 + _minor) * 397 + _build) * 397 + _revision;
    }

    /// <summary>Always four parts, always invariant: this text is group-key material, so it may never
    /// depend on a culture or on how many parts the declaration happened to write.</summary>
    public override string ToString()
    {
        return UsBootstrapLayer.CanonicalVersionText(_major, _minor, _build, _revision);
    }
}