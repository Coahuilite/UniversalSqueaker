using Verse;

namespace UniversalSqueaker;

// A declaration is attributed to the contributing mod, independently of its subject or sound.
internal static class ContributionAccess
{
    internal static bool Allows(Def declaration)
        => declaration.modContentPack is { } source && DiscoveryRuntime.AcceptsPackage?.Invoke(UsPackageIdentity.Of(source)) == true;
}
