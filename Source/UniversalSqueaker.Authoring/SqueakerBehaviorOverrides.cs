using System.Reflection;
using System.Runtime.CompilerServices;

namespace UniversalSqueaker;

public enum BehaviorOverrideResult { Rejected = 0, KernelUnavailable = 1, Queued = 2, Committed = 3 }

/// <summary>Replace one complete sparse player override without opening a settings window.</summary>
public static class SqueakerBehaviorOverrides
{
    /// <summary>Queue replacement of one race/action row. Omitted values inherit; no immediate disk write.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static BehaviorOverrideResult QueueRaceOverride(string race, string action, BehaviorValues values, out string diagnostic)
        => Queue(Assembly.GetCallingAssembly(), "Pawn", "", race, "", action, values, out diagnostic);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static BehaviorOverrideResult QueueOverride(string family, string targetNamespace, string target, string child,
        string action, BehaviorValues values, out string diagnostic)
        => Queue(Assembly.GetCallingAssembly(), family, targetNamespace, target, child, action, values, out diagnostic);

    private static BehaviorOverrideResult Queue(Assembly caller, string family, string targetNamespace, string target, string child,
        string action, BehaviorValues values, out string diagnostic)
    {
        var kernel = DiscoveryRuntime.Kernel;
        if (!DiscoveryRuntime.Ready || kernel == null)
        {
            diagnostic = DiscoveryRuntime.Failure;
            return BehaviorOverrideResult.KernelUnavailable;
        }
        if (!DiscoveryRuntime.Admits(caller))
        {
            diagnostic = "IncompatibleClient";
            return BehaviorOverrideResult.Rejected;
        }
        return kernel.QueueOverride(caller, family, targetNamespace, target, child, action, values, out diagnostic);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static BehaviorOverrideResult CommitOverride(string family, string targetNamespace, string target, string child,
        string action, BehaviorValues values, out string diagnostic)
    {
        var kernel = DiscoveryRuntime.Kernel;
        if (!DiscoveryRuntime.Ready || kernel == null)
        {
            diagnostic = DiscoveryRuntime.Failure;
            return BehaviorOverrideResult.KernelUnavailable;
        }
        var caller = Assembly.GetCallingAssembly();
        if (!DiscoveryRuntime.Admits(caller))
        {
            diagnostic = "IncompatibleClient";
            return BehaviorOverrideResult.Rejected;
        }
        return kernel.CommitOverride(caller, family, targetNamespace, target, child, action, values, out diagnostic);
    }
}
