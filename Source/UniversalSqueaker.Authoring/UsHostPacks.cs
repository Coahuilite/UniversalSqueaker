using System.Reflection;
using System.Runtime.CompilerServices;

namespace UniversalSqueaker;

/// <summary>Enabled and Disabled describe the host preference. Queued is not a disk receipt.</summary>
public enum OwnPackResult
{
    Unavailable, ManagedByOfficial, NotAuthorized, UnknownPack, Enabled, Disabled, Queued
}

/// <summary>Controls a declared voice pack belonging to the calling host, on the game thread.</summary>
public static class UsHostPacks
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static OwnPackResult Read(string defName) => Access(Assembly.GetCallingAssembly(), defName, null);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static OwnPackResult SetEnabled(string defName, bool enabled)
        => Access(Assembly.GetCallingAssembly(), defName, enabled);

    private static OwnPackResult Access(Assembly caller, string defName, bool? enabled)
    {
        if (!DiscoveryRuntime.Ready || DiscoveryRuntime.Kernel is not { } kernel) return OwnPackResult.Unavailable;
        if (!DiscoveryRuntime.Admits(caller)) return OwnPackResult.NotAuthorized;
        return kernel.OwnPack(caller, defName, enabled);
    }
}
