using System;

namespace UniversalSqueaker.Responses;

public interface ISustainedHandle
{
    bool Active { get; }
    void Maintain();
    void End();
}

public readonly struct SustainedStart
{
    public readonly PlaybackReceipt Receipt;
    public readonly ISustainedHandle? Handle;
    public SustainedStart(PlaybackReceipt receipt, ISustainedHandle? handle = null)
    {
        Receipt = receipt;
        Handle = handle;
    }
}

/// <summary>One owned slot. Preparation belongs before Dispatch; this owner never selects or retries audio.</summary>
public sealed class SustainedPlayback
{
    private ISustainedHandle? handle;
    private string key = "";
    private int priority;
    private Condition? condition;
    private AudioCandidate? audio;
    private long nextReview;
    public string LastEndReason { get; private set; } = "";
    internal long EndRevision { get; private set; }
    public bool Active => handle?.Active == true;
    // An inactive native handle still needs a maintenance pass to detach.
    internal bool HasHandle => handle != null;
    public string ActiveKey => Active ? key : "";
    internal AudioCandidate? ActiveAudio => Active ? audio : null;
    public bool ReviewDue(long tick) => Active && tick >= nextReview;

    public PlaybackReceipt Dispatch(PlaybackRequest request, bool sustainedMaterial, Func<SustainedStart> startPrepared)
    {
        bool active;
        try
        {
            active = CheckActiveAndDetachExpired();
        }
        catch (Exception error)
        {
            return new PlaybackReceipt(PlaybackResult.Rejected, "SlotCheckFault:" + error.GetType().Name);
        }
        if (active)
        {
            if (key == request.Action)
            {
                handle!.Maintain();
                return new PlaybackReceipt(PlaybackResult.AlreadyActive, "SameOwnedSustainer");
            }
            if (request.Priority <= priority)
            {
                return new PlaybackReceipt(PlaybackResult.Rejected, "ExistingHigherOrEqualSustainer");
            }
            if (!Stop("HigherPriorityReplacement"))
            {
                return new PlaybackReceipt(PlaybackResult.Rejected, "NewStartNotEntered:" + LastEndReason);
            }
        }
        SustainedStart result;
        try
        {
            result = startPrepared();
        }
        catch (Exception error)
        {
            return new PlaybackReceipt(PlaybackResult.Indeterminate, "StartFault:" + error.GetType().Name);
        }
        if (sustainedMaterial)
        {
            if (result.Receipt.Result != PlaybackResult.Dispatched)
            {
                return result.Receipt;
            }
            if (result.Handle?.Active != true)
            {
                return new PlaybackReceipt(PlaybackResult.Indeterminate, "NoEffectiveSustainerAfterCall");
            }
            handle = result.Handle;
            key = request.Action;
            priority = request.Priority;
            condition = request.Condition;
            audio = request.Audio;
            nextReview = TickDeadline.Add(request.Tick, 60);
        }
        return result.Receipt;
    }

    public string Review(long tick, FactSnapshot facts)
        => Review(tick, facts, null, false);

    public string Review(long tick, FactSnapshot facts, Condition? currentCondition, bool force)
    {
        if (!CheckActiveAndDetachExpired() || !force && tick < nextReview)
        {
            return "NotDue";
        }
        nextReview = TickDeadline.Add(tick, 60);
        condition = currentCondition ?? condition;
        Truth truth;
        try
        {
            truth = condition?.Evaluate(facts) ?? Truth.Unknown;
        }
        catch (Exception)
        {
            truth = Truth.Unknown;
        }
        if (truth != Truth.True)
        {
            Stop(truth == Truth.False ? "StateBecameFalse" : "StateReviewUnknown");
            return LastEndReason;
        }
        return "StateStillTrue";
    }
    public void Maintain()
    {
        if (CheckActiveAndDetachExpired()) handle!.Maintain();
    }

    // Only mutation paths retire an expired handle. The adapter observes native
    // inactivity separately from an explicit Stop and its end revision.
    private bool CheckActiveAndDetachExpired()
    {
        if (handle == null) return false;
        if (handle.Active) return true;
        Detach();
        return false;
    }

    private ISustainedHandle? Detach()
    {
        var old = handle;
        handle = null;
        key = "";
        priority = 0;
        condition = null;
        audio = null;
        nextReview = 0;
        return old;
    }

    public bool Stop(string reason)
    {
        EndRevision++;
        var old = Detach();
        LastEndReason = reason;
        try
        {
            if (old?.Active == true)
            {
                old.End();
            }
            return true;
        }
        catch (Exception error)
        {
            // The old end is uncertain, but the replacement callback has not been entered.
            // Detach first so lifecycle cleanup cannot repeat a non-idempotent End.
            LastEndReason = reason + ":EndFault:" + error.GetType().Name;
            return false;
        }
    }
}
