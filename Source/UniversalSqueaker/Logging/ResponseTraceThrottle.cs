using System;

namespace UniversalSqueaker;

/// <summary>
/// Per-subject rate limiter and silent-state-poll deduplicator for detailed kernel response traces.
/// Within each 60-second window, identical silent state polls (no explicit event, no playback receipt,
/// same race/child/action/reason/gate/diagnostics/configuration) emit once and fold subsequent repeats
/// into the suppressed count; events, playback receipts, changed outcomes, and window rollovers always
/// emit (up to 64 per 60s).
/// </summary>
internal struct ResponseTraceThrottle
{
    internal const int WindowLimit = 64;
    internal const double WindowSeconds = 60.0;

    private readonly struct SilentStateSignature : IEquatable<SilentStateSignature>
    {
        private readonly string race, child, action, reason, gate, diagnostics;
        private readonly long configurationId;

        internal SilentStateSignature(
            string race,
            string child,
            string action,
            string reason,
            string gate,
            string diagnostics,
            long configurationId)
        {
            this.race = race;
            this.child = child;
            this.action = action;
            this.reason = reason;
            this.gate = gate;
            this.diagnostics = diagnostics;
            this.configurationId = configurationId;
        }

        public bool Equals(SilentStateSignature other)
            => configurationId == other.configurationId
                && string.Equals(race, other.race, StringComparison.Ordinal)
                && string.Equals(child, other.child, StringComparison.Ordinal)
                && string.Equals(action, other.action, StringComparison.Ordinal)
                && string.Equals(reason, other.reason, StringComparison.Ordinal)
                && string.Equals(gate, other.gate, StringComparison.Ordinal)
                && string.Equals(diagnostics, other.diagnostics, StringComparison.Ordinal);
    }

    private bool hasWindow;
    private int attempts;
    private long suppressed;
    private double windowStart;
    private double until;
    private bool hasLastSilentState;
    private SilentStateSignature lastSilentState;

    private double NormalizeClock(double nowSeconds)
        => double.IsFinite(nowSeconds) && nowSeconds >= 0d
            ? nowSeconds
            : hasWindow ? windowStart : 0d;

    internal bool CanEmit(double nowSeconds)
    {
        if (!hasWindow) return true;
        double now = NormalizeClock(nowSeconds);
        return attempts < WindowLimit || now >= until || now < windowStart;
    }

    internal void Reset()
    {
        hasWindow = false;
        attempts = 0;
        suppressed = 0;
        windowStart = 0;
        until = 0;
        hasLastSilentState = false;
        lastSilentState = default;
    }

    internal bool TryBeginEmit(
        double nowSeconds,
        bool isEvent,
        bool hasReceipt,
        string? race,
        string? child,
        string? action,
        string? reason,
        string? gate,
        string? diagnostics,
        long configurationId,
        out long previousSuppressed,
        out double windowUntil,
        out bool exhausted)
    {
        double now = NormalizeClock(nowSeconds);
        previousSuppressed = 0;
        if (!hasWindow || now >= until || now < windowStart)
        {
            previousSuppressed = suppressed;
            hasWindow = true;
            attempts = 0;
            suppressed = 0;
            windowStart = now;
            until = now + WindowSeconds;
            hasLastSilentState = false;
            lastSilentState = default;
        }

        windowUntil = until;
        if (attempts >= WindowLimit)
        {
            suppressed++;
            exhausted = false;
            return false;
        }

        if (!isEvent && !hasReceipt)
        {
            var signature = new SilentStateSignature(
                race ?? "",
                child ?? "",
                action ?? "",
                reason ?? "",
                gate ?? "",
                diagnostics ?? "",
                configurationId);
            if (hasLastSilentState && lastSilentState.Equals(signature))
            {
                suppressed++;
                exhausted = false;
                return false;
            }
            lastSilentState = signature;
            hasLastSilentState = true;
        }
        else
        {
            hasLastSilentState = false;
            lastSilentState = default;
        }

        attempts++;
        exhausted = attempts == WindowLimit;
        return true;
    }
}
