namespace UniversalSqueaker;

public enum BehaviorOverrideResult { Rejected = 0, KernelUnavailable = 1, Queued = 2, Committed = 3 }

/// <summary>Replace one complete sparse player override without opening a settings window.</summary>
public static class SqueakerBehaviorOverrides
{
    public static BehaviorOverrideResult QueueOverride(string family, string targetNamespace, string target, string child,
        string action, BehaviorValues values, out string diagnostic)
    {
        var kernel = DiscoveryRuntime.Kernel;
        if (!DiscoveryRuntime.Ready || kernel == null)
        {
            diagnostic = DiscoveryRuntime.Failure;
            return BehaviorOverrideResult.KernelUnavailable;
        }
        return kernel.QueueOverride(family, targetNamespace, target, child, action, values, out diagnostic);
    }

    public static BehaviorOverrideResult CommitOverride(string family, string targetNamespace, string target, string child,
        string action, BehaviorValues values, out string diagnostic)
    {
        var kernel = DiscoveryRuntime.Kernel;
        if (!DiscoveryRuntime.Ready || kernel == null)
        {
            diagnostic = DiscoveryRuntime.Failure;
            return BehaviorOverrideResult.KernelUnavailable;
        }
        return kernel.CommitOverride(family, targetNamespace, target, child, action, values, out diagnostic);
    }
}
