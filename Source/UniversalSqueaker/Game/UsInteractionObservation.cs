#if !(US_SPLIT_KERNEL && US_RW17)
using System.Diagnostics;
#endif
using UniversalSqueaker.Responses;

namespace UniversalSqueaker;

/// <summary>Main-thread root serials survive owner/map resets; timestamps are sampled at acceptance.</summary>
internal static class UsInteractionObservation
{
    private static long serial;
    internal static long NewRoot() => checked(++serial);

    // Acceptance and subsequent maintenance/end observations share one monotonic origin.
#if US_SPLIT_KERNEL && US_RW17
    internal static double RealtimeSeconds => Waylith.Time.RealtimeSinceStartupAsDouble;
#else
    internal static double RealtimeSeconds => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;
#endif

    internal static InteractionOpportunity Accepted(string fact, long root)
        => new(fact, root, RealtimeSeconds);
}
