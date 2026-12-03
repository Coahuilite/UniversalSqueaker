using System;
using System.Globalization;

namespace UniversalSqueaker.Bootstrap;

/// <summary>
/// The vocabulary and the fixed names of the execution-free kernel preflight layer
/// (EMBEDDED-MODE-DESIGN.md section 1 row 1, sections 3.1-3.2).
///
/// Nothing here loads, binds, patches, reflects over or otherwise executes a candidate assembly.
/// These types only record what a caller DECLARES about a package that is on disk, and rank those
/// declarations against each other. A result produced by this layer is therefore never a load result:
/// <see cref="UsBootstrapLayer.GrantsLoadOrBinding"/> and <see cref="UsSelectionResult.IsBindingAuthorized"/>
/// are the compile-time and result-time forms of that boundary, and the irreversible phase
/// (CommitBind, section 3.3) has no entry point in this assembly.
/// </summary>
public static class UsBootstrapLayer
{
    /// <summary>Hard marker, not a setting: no member of this layer authorizes a CLR binding, an
    /// <c>Attach</c> call or a runtime stage advance. A caller that treats a winner of the
    /// compatibility order as "loaded" is misreading this layer, and nothing here can stop that
    /// except this constant and the absent API.</summary>
    public const bool GrantsLoadOrBinding = false;

    /// <summary>Identifies which slice of the preflight contract these bytes implement:
    /// 1 = deterministic compatibility selection plus on-disk carrier evidence
    /// (sections 3.1-3.2 steps 1, 2, 3-partial, 4 and 5). It does NOT include the static PE/metadata
    /// parser (step 3's AssemblyDef / AssemblyRef / <c>Attach</c> MethodDef checks) nor the frozen
    /// locator hand-over protocol (section 2.1). A consumer that requires those must not read a
    /// higher number into the current assembly: the value only rises when the layer actually lands.</summary>
    public const int SelectionLayerVersion = 1;

    /// <summary>Measured product identity: the <c>packageId</c> element of <c>About/About.xml</c> in
    /// this repository. Only a carrier from this package may be ranked as the official standalone
    /// (§3.2 step 4-5 tie-break), so the constant lives with the selection rule, not with a caller.</summary>
    public const string OfficialStandalonePackageId = "coahuilite.universalsqueaker";

    /// <summary>Section 1 path convention: the non-scanning kernel payload directory, below the
    /// effective per-target load folder. Keeping the names here means the probe and the future
    /// packer read one source of truth.</summary>
    public const string KernelDirectoryName = "UsKernel";
    /// <summary>Candidate carrier manifest file name inside <see cref="KernelDirectoryName"/>.
    /// No shipped 0.6.x sample of this file exists yet in the repository or in any staged package;
    /// see docs/development/bootstrap-preflight.md §9 (还缺哪一层), item 2.</summary>
    public const string ManifestFileName = "UsKernelManifest.xml";
    /// <summary>The directory the game itself scans (1.6 <c>Verse/ModContentPack.cs:418-455</c>,
    /// 1.7 <c>Verse/ModContentPack.cs:507-525</c> reach it through
    /// <c>GetAllFilesForModPreserveOrder(mod, "Assemblies", ...)</c>).</summary>
    public const string AssembliesDirectoryName = "Assemblies";
    /// <summary>Repository's own common-content directory name, mirroring the game constant
    /// <c>ModContentPack.CommonFolderName</c> (1.6 <c>Verse/ModContentPack.cs:64</c>), which the
    /// default folder order places between the version directory and the package root.</summary>
    public const string CommonDirectoryName = "Common";
    public const string AboutDirectoryName = "About";
    public const string AboutFileName = "About.xml";
    public const string LoadFoldersFileName = "LoadFolders.xml";

    /// <summary>Legacy monolith marker, by BINARY LAYOUT and not by version: section 2.2 measures that
    /// commit <c>bbce3ad</c> already compiled a <c>0.6.0</c> monolith under this file name, so a version
    /// test cannot separate the retiring monolith from a split carrier.</summary>
    public const string LegacyMonolithFileName = "UniversalSqueaker.dll";
    /// <summary>Presence of this assembly is what distinguishes a split standalone carrier from the
    /// retiring monolith (§3.2 step 2).</summary>
    public const string StandaloneAssemblyFileName = "UniversalSqueaker.Standalone.dll";

    /// <summary>Single bounded read (§3.2 step 3 "单次读入受限字节"): a payload larger than this is
    /// never hashed-as-healthy, it is recorded as oversized and its offer is excluded. The bound
    /// exists because the probe reads a candidate fully into memory precisely so that no path is
    /// reopened after verification (the TOCTOU posture of §3.3). It is a safety ceiling and deliberately
    /// loose: the largest real 0.6.x managed payload that exists in this product line today is a 0.6.x
    /// pure-BCL assembly of about 153 KiB, so this ceiling is never the reason a legitimate carrier
    /// fails - the reason must always be a missing file, a partial read or a digest mismatch.</summary>
    public const long DefaultMaxPayloadBytes = 64L * 1024L * 1024L;

    /// <summary>Canonical package identity: trimmed, invariant-lowercase, ordinal. §3.2 step 1
    /// deduplicates requirements "按规范小写 PackageId", and every tie-break in this assembly is
    /// ordinal, so normalization belongs at the boundary where a foreign string becomes an identity.
    /// The guards are explicit null tests rather than <c>string.IsNullOrEmpty</c>: the net472 reference
    /// assemblies carry no nullability annotation on that helper, so it cannot refine the state there.
    /// Same reason in every parser below.</summary>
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

/// <summary>Which compiler/runtime seam a carrier was built for. §3.1's first conjunct is an
/// equality against the CURRENT target, so this axis is decided by the caller (the locator knows the
/// running game), never guessed from the process: this assembly holds no game reference and therefore
/// cannot read <c>VersionControl.CurrentVersionString</c>. Accepting a declared framework name and a
/// declared RimWorld version, and cross-checking the two, is the whole job.</summary>
public enum UsRuntimeTargetKind
{
    /// <summary>Nothing usable was declared. Never matches anything, including another Unknown.</summary>
    Unknown = 0,
    /// <summary>RimWorld 1.6 on <c>net472</c> (Mono).</summary>
    RimWorld16Net472 = 1,
    /// <summary>RimWorld 1.7 on <c>net10.0</c> (CoreCLR).</summary>
    RimWorld17Net100 = 2,
}

/// <summary>The target axis as a value, so an offer cannot be compared to a mistyped string.</summary>
public readonly struct UsRuntimeTarget : IEquatable<UsRuntimeTarget>
{
    private readonly UsRuntimeTargetKind _kind;

    private UsRuntimeTarget(UsRuntimeTargetKind kind)
    {
        _kind = kind;
    }

    public static UsRuntimeTarget Unknown { get { return new UsRuntimeTarget(UsRuntimeTargetKind.Unknown); } }
    public static UsRuntimeTarget RimWorld16 { get { return new UsRuntimeTarget(UsRuntimeTargetKind.RimWorld16Net472); } }
    public static UsRuntimeTarget RimWorld17 { get { return new UsRuntimeTarget(UsRuntimeTargetKind.RimWorld17Net100); } }

    public UsRuntimeTargetKind Kind { get { return _kind; } }
    public bool IsAssigned { get { return _kind != UsRuntimeTargetKind.Unknown; } }

    /// <summary>The canonical framework text a manifest may declare and a packer must match.</summary>
    public string FrameworkName
    {
        get
        {
            switch (_kind)
            {
                case UsRuntimeTargetKind.RimWorld16Net472: return "net472";
                case UsRuntimeTargetKind.RimWorld17Net100: return "net10.0";
                default: return "unknown";
            }
        }
    }

    /// <summary>The per-target content directory of the measured 0.6.x layout (<c>1.6/</c>,
    /// <c>1.7/</c> next to <c>About/</c>), i.e. the directory the game puts first in
    /// <c>foldersToLoadDescendingOrder</c> when no LoadFolders override applies.</summary>
    public string GameVersionFolder
    {
        get
        {
            switch (_kind)
            {
                case UsRuntimeTargetKind.RimWorld16Net472: return "1.6";
                case UsRuntimeTargetKind.RimWorld17Net100: return "1.7";
                default: return string.Empty;
            }
        }
    }

    public int ExpectedRimWorldMajor
    {
        get { return _kind == UsRuntimeTargetKind.Unknown ? 0 : 1; }
    }

    public int ExpectedRimWorldMinor
    {
        get
        {
            switch (_kind)
            {
                case UsRuntimeTargetKind.RimWorld16Net472: return 6;
                case UsRuntimeTargetKind.RimWorld17Net100: return 7;
                default: return 0;
            }
        }
    }

    /// <summary>Accepts a declared target framework only (the manifest's <c>targetFramework</c>
    /// vocabulary): <c>net472</c> / <c>net10.0</c> and their <c>AssemblyMetadata</c>
    /// <c>TargetFrameworkAttribute</c> long forms. A game version string is NOT accepted here: the
    /// two axes are cross-checked by <see cref="MatchesRimWorldVersion"/>, because a manifest that
    /// mixes them (net472 declaring 1.7) is exactly the ambiguity §3.2 must not silently rank.</summary>
    public static bool TryParseFramework(string? raw, out UsRuntimeTarget target)
    {
        target = Unknown;
        if (raw == null || raw.Length == 0) return false;
        var name = raw.Trim().ToLowerInvariant();
        if (name == "net472" || name == "net472-client" || name == ".netframework,version=v4.7.2")
        {
            target = RimWorld16;
            return true;
        }
        if (name == "net10.0" || name == ".netcoreapp,version=v10.0" || name == ".net,version=v10.0")
        {
            target = RimWorld17;
            return true;
        }
        return false;
    }

    /// <summary>Cross-check of the second declared axis. Only major.minor is compared: the game's own
    /// folder choice uses <c>VersionControl.CurrentVersionStringWithoutBuild</c> (1.6
    /// <c>Verse/ModContentPack.cs:308</c>), so a build-number suffix is not a target contradiction.</summary>
    public bool MatchesRimWorldVersion(string? raw)
    {
        if (!IsAssigned || raw == null || raw.Length == 0) return false;
        Version? version;
        if (!Version.TryParse(raw.Trim(), out version) || version == null) return false;
        return version.Major == ExpectedRimWorldMajor && version.Minor == ExpectedRimWorldMinor;
    }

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

/// <summary>The breaking-change epoch axis (§3.1 conjunct 2, and the <c>Contracts.V{epoch}</c> name
/// of §1 row 2). A value, not a string, because the range sanity test below needs arithmetic on it:
/// epoch 0.6 spans [0.6.0, 0.7.0), which is what makes a "[0.6.0, 0.8.0)" declaration illegal rather
/// than merely wide.</summary>
public readonly struct UsApiEpoch : IEquatable<UsApiEpoch>, IComparable<UsApiEpoch>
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

    /// <summary>The only epoch 0.6.x declares.</summary>
    public static UsApiEpoch V06 { get { return new UsApiEpoch(0, 6); } }

    public int Major { get { return _major; } }
    public int Minor { get { return _minor; } }

    /// <summary>An all-zero epoch means "unset", never epoch 0.0: a manifest that omits the element
    /// must not take part in the epoch equality of §3.1.</summary>
    public bool IsAssigned { get { return _major != 0 || _minor != 0; } }

    /// <summary>EpochFloor(epoch) of §3.1: the first kernel version that may satisfy this epoch.</summary>
    public UsKernelVersion Floor { get { return new UsKernelVersion(_major, _minor, 0, 0); } }

    /// <summary>EpochCeiling(epoch) of §3.1, exclusive. One minor step, because a breaking epoch in
    /// this product line is a minor step: §2.2 and §1 row 2 both name 0.7.0 as the epoch that gets
    /// <c>.V07</c> instead of 0.6.x bytes.</summary>
    public UsKernelVersion Ceiling
    {
        get
        {
            if (_minor >= MaximumDeclaredComponent) return new UsKernelVersion(_major, _minor, 0, 0);
            return new UsKernelVersion(_major, _minor + 1, 0, 0);
        }
    }

    /// <summary>The <c>Contracts.V{epoch}</c> token of §1 row 2. Defined for the 0.x line only
    /// (0.6 to <c>V06</c>, 0.7 to <c>V07</c>), which is the range the adopted change actually names;
    /// a major epoch beyond 0 has no frozen naming rule in either pillar document, so this returns
    /// false instead of inventing one - the caller must then treat the epoch as unsupported rather
    /// than guess an assembly name that a later freeze would contradict.</summary>
    public bool TryContractToken(out string token)
    {
        token = string.Empty;
        if (!IsAssigned || _major != 0 || _minor > 99) return false;
        token = "V" + _minor.ToString("D2", CultureInfo.InvariantCulture);
        return true;
    }

    /// <summary>The contracts assembly name for this epoch, or empty when the naming rule above is
    /// not defined. The static PE layer (§3.2 step 3) is the consumer that must match it against the
    /// candidate's <c>AssemblyRef</c>; this slice only produces the expected name.</summary>
    public string ContractsAssemblyName
    {
        get
        {
            string token;
            if (!TryContractToken(out token)) return string.Empty;
            return "UniversalSqueaker.Contracts." + token;
        }
    }

    /// <summary>Accepts the two declared forms the manifest vocabulary may use: the dotted epoch
    /// (<c>0.6</c>) and the contract token (<c>V06</c>). Anything else - a four-part version, a range,
    /// an empty element - is not an epoch and is rejected at the boundary.</summary>
    public static bool TryParse(string? raw, out UsApiEpoch epoch)
    {
        epoch = default(UsApiEpoch);
        if (raw == null || raw.Length == 0) return false;
        var text = raw.Trim();
        if (text.Length >= 2 && (text[0] == 'v' || text[0] == 'V'))
        {
            int tokenMinor;
            var digits = text.Substring(1);
            if (!TryInt(digits, out tokenMinor)) return false;
            if (tokenMinor < 1 || tokenMinor > 99) return false;
            epoch = new UsApiEpoch(0, tokenMinor);
            return true;
        }
        var parts = text.Split('.');
        if (parts.Length != 2) return false;
        int major, minor;
        if (!TryInt(parts[0], out major) || !TryInt(parts[1], out minor)) return false;
        if (major < 0 || minor < 1 || major > MaximumDeclaredComponent || minor > MaximumDeclaredComponent) return false;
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
/// defined one, so "0.6" and "0.6.0" would be different sort keys while being the same carrier, and
/// §3.2 step 4's hash-conflict grouping depends on "0.6", "0.6.0" and "0.6.0.0" landing in ONE group.
/// Missing parts are therefore normalized to zero, and every comparison and every group key uses the
/// canonical four-part text.</summary>
public readonly struct UsKernelVersion : IEquatable<UsKernelVersion>, IComparable<UsKernelVersion>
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
