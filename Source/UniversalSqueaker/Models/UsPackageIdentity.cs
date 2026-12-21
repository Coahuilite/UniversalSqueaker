using System;
using Verse;

namespace UniversalSqueaker;

// RimWorld disambiguates an installed Workshop copy even if the local copy is disabled.
// Keep the actual pack for files, settings and assembly ownership. Only the ID used by
// declarations is shared across installs, and a literal suffix in About.xml is significant.
internal static class UsPackageIdentity
{
    internal static string Of(ModContentPack? pack)
    {
        if (pack == null) return "";
        string runtime = pack.PackageId ?? "";
        const string suffix = "_steam";
        if (!runtime.EndsWith(suffix, StringComparison.Ordinal)) return runtime;
        var original = runtime.AsSpan(0, runtime.Length - suffix.Length);
        string declared = pack.PackageIdPlayerFacing;
        if (original.IsEmpty || !original.Equals(declared, StringComparison.OrdinalIgnoreCase)) return runtime;
        return original.SequenceEqual(declared) ? declared : original.ToString();
    }
}
