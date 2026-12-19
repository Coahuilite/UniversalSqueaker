using System;
using System.IO;

namespace UniversalSqueaker;

public enum SettingsSaveState { Idle, Saving, Saved, Failed }

/// <summary>
/// One synchronous physical-save owner. Callers supply realtime and the actual persistence boundary.
///
/// A failed generation is never poisoned by its first failed attempt, but it is also not retried just
/// because a frame passed. Only a fault that plausibly describes the file or device being momentarily
/// unavailable - another process holding the target, a half-written document, a sharing violation, a
/// timeout - keeps the same generation retryable, a bounded number of times on a widening gap, so the
/// idle pump neither loses that write nor repeats disk work every frame. A serializer fault, a
/// programming fault, and a document this build has decided it may not replace are settled: they wait
/// for an explicit retry, for a new edit, or for the next real write to read different bytes. The
/// visible state stays Failed until an attempt actually resolves it, so nothing is ever reported as
/// saved on the strength of an intention.
///
/// One close of one generation buys one retry. A close that could not run because the engine was saving
/// hands that retry to the owner as a ticket on its generation, and the next frame that may write spends
/// it with the same forced, closing meaning the close itself had; further closes of that generation buy
/// nothing.
/// </summary>
public sealed class SettingsSaveOwner
{
    private const int AutomaticRetries = 4;
    // The initial failure counts toward AutomaticRetries. Ordinary waits are 1.5, 6 and 24 real seconds.
    private const double FirstRetryDelay = 1.5;
    private const double RetryGrowth = 4;

    private long requested, persisted, failed = -1, closeRetried = -1, closingTicket = -1;
    private double due, statusUntil, retryNotBefore;
    private int automaticRetries;
    private bool writing, retryableFault;
    private string publicationKind = "Committed";
    public long RequestCount { get; private set; }
    public long PhysicalSaveCount { get; private set; }
    public SettingsSaveState State { get; private set; }
    public bool Dirty => requested > persisted;
    internal bool Writing => writing;
    public bool PublicationPending { get; private set; }
    public long Generation => requested;
    public string Failure { get; private set; } = "";
    public bool StatusVisible(double realtime) => State == SettingsSaveState.Saving || State == SettingsSaveState.Failed || realtime < statusUntil;

    /// <summary>Whether a momentary fault still owes this generation an automatic attempt. Callers hold
    /// back a player announcement until nothing is owed, so a lock that clears a frame later is not
    /// announced as lost work.</summary>
    public bool AutomaticRetryPending => failed == requested && retryableFault && automaticRetries < AutomaticRetries;

    /// <summary>
    /// Park this generation's single closing retry on a frame that may actually write. False when the
    /// generation has already spent that retry (inline or deferred) or already has one parked, which is
    /// what keeps repeated closes of one generation from multiplying attempts. A newer edit supersedes a
    /// parked ticket by generation, because the newer write carries the same memory.
    /// </summary>
    internal bool DeferClosingRetry()
    {
        if (!Dirty || closeRetried == requested || closingTicket == requested) return false;
        closingTicket = requested;
        return true;
    }

    public void Edited(double realtime)
    {
        RequestCount++; requested++; failed = -1; due = realtime + .35;
        State = SettingsSaveState.Saving;
        // A new generation is a new decision: neither the previous fault's backoff nor its classification
        // carries over, and the next attempt reads whatever is on disk now.
        retryableFault = false; automaticRetries = 0; retryNotBefore = 0;
    }

    public bool Flush(double realtime, Action write, bool force = false, bool closing = false)
    {
        if (writing || !Dirty) return false;
        // Same-generation protection stays: an ordinary or forced framework pass never spins a decided
        // failure. Three bounded ways forward - a momentary retry whose backoff has come due, the parked
        // closing retry of this generation, and a live close that has not used its one retry yet.
        bool failedGeneration = failed == requested;
        bool boundedRetry = failedGeneration && retryableFault && automaticRetries < AutomaticRetries
            && realtime >= retryNotBefore;
        bool owed = closingTicket == requested;
        bool closingRetry = closing && closeRetried != requested;
        if (failedGeneration && !(boundedRetry || owed || closingRetry)) return false;
        // The parked ticket keeps the close's own forced meaning; an ordinary pass still waits out the
        // debounce, and a debounce refusal consumes nothing.
        if (!force && !owed && realtime < due) return false;
        if (failedGeneration) failed = -1;
        if (owed || closingRetry) closeRetried = requested;
        closingTicket = -1;
        long generation = requested;
        try
        {
            writing = true; State = SettingsSaveState.Saving;
            write();
            Confirm(generation, realtime);
            return true;
        }
        catch (Exception error)
        {
            failed = generation; State = SettingsSaveState.Failed;
            Failure = error.GetType().Name + ":" + error.Message;
            statusUntil = double.PositiveInfinity;
            if (error is IOException || error is UnauthorizedAccessException || error is TimeoutException)
            {
                // Momentary shape: keep this generation retryable, a bounded number of times, widening.
                retryableFault = true; automaticRetries++;
                retryNotBefore = realtime + FirstRetryDelay * Math.Pow(RetryGrowth, automaticRetries - 1);
            }
            else
            {
                // Settled: a document refusal (InvalidDataException from the writer-side lock) or a
                // serializer/programming fault. No frame will change either answer.
                retryableFault = false; automaticRetries = 0; retryNotBefore = double.PositiveInfinity;
            }
            return false;
        }
        finally { writing = false; }
    }

    public bool CommitAtomic(double realtime, Func<bool> persistCandidate, out string failure)
    {
        failure = "";
        if (writing) { failure = "SettingsWriteInProgress"; return false; }
        long generation = requested;
        try
        {
            writing = true;
            if (!persistCandidate()) { failure = "CandidatePersistenceRejected"; return false; }
            Confirm(generation, realtime);
            return true;
        }
        catch (Exception error) { failure = error.GetType().Name + ":" + error.Message; return false; }
        finally { writing = false; }
    }

    /// <summary>Disk is already committed. Failure schedules publication repair, never a second disk transaction.</summary>
    public bool PublishCommitted(Action publish, out string failure)
        => PublishAdopted("Committed", publish, out failure);

    // An ordinary edit remains queued even if runtime publication fails.
    internal bool PublishQueued(Action publish, out string failure)
        => PublishAdopted("Queued", publish, out failure);

    internal bool PublishDiscarded(Action publish, out string failure)
        => PublishAdopted("Discarded", publish, out failure);

    private bool PublishAdopted(string kind, Action publish, out string failure)
    {
        publicationKind = kind;
        failure = "";
        try { publish(); PublicationPending = false; return true; }
        catch (Exception error)
        {
            PublicationPending = true;
            failure = kind + ":RuntimePublishFailed:" + error.GetType().Name;
            return false;
        }
    }
    public bool RepairPublication(Action publish, out string failure)
    {
        failure = "";
        return !PublicationPending || PublishAdopted(publicationKind, publish, out failure);
    }
    /// <summary>The player asking again: the same dirty generation forgets a settled refusal, gets a fresh
    /// bounded budget for a momentary one, and its document verdict is re-read from disk rather than
    /// remembered. A parked closing retry is left alone - it is still owed.</summary>
    public void Retry()
    {
        if (!Dirty) return;
        failed = -1; due = double.NegativeInfinity;
        retryableFault = false; automaticRetries = 0; retryNotBefore = 0;
    }
    // Reconcile the same queue after removing a window's uncommitted operation set. This is not a
    // physical save and must not confirm or revive the generation that has just been cancelled.
    internal void ReconcileAfterDiscard(bool remaining, double realtime)
    {
        if (writing) throw new InvalidOperationException("SettingsWriteInProgress");
        requested++;
        failed = closeRetried = closingTicket = -1;
        retryableFault = false; automaticRetries = 0; retryNotBefore = 0;
        Failure = "";
        if (remaining) { due = realtime + .35; State = SettingsSaveState.Saving; }
        else { persisted = requested; State = SettingsSaveState.Idle; statusUntil = realtime; }
    }
    public void TickStatus(double realtime)
    { if (!Dirty && State == SettingsSaveState.Saved && realtime >= statusUntil) State = SettingsSaveState.Idle; }

    private void Confirm(long generation, double realtime)
    {
        PhysicalSaveCount++; persisted = Math.Max(persisted, generation);
        if (failed <= generation)
        {
            failed = -1; retryableFault = false; automaticRetries = 0; retryNotBefore = 0;
        }
        if (closeRetried <= generation) closeRetried = -1;
        if (closingTicket <= generation) closingTicket = -1;
        Failure = "";
        State = Dirty ? SettingsSaveState.Saving : SettingsSaveState.Saved;
        if (!Dirty) due = realtime;
        statusUntil = realtime + 1.8;
    }
}
