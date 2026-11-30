using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using RimWorld;
using UnityEngine;
using Verse;

namespace UniversalSqueaker;

/// <summary>1.6 serialization/notification adapter for the single neutral save owner.</summary>
internal sealed class GameSettingsPersistence
{
    // One verdict slot that a transaction discards the moment a writer touches the target, plus one
    // merged background pass that refills it. The split is deliberate: the main thread does the only disk
    // read (one short open, a complete bounded read, an end-of-file probe, closed again) and hands over
    // unparsed immutable bytes; the task parses a MemoryStream and never opens a file or a Verse member,
    // so there is no handle for a physical write to collide with and nothing to wait for. A miss or a lost
    // sample costs the transaction its own stream pass - a real save never depends on pre-warming, and no
    // thread is ever blocked on this cache.
    private const int ScratchBytes = 4 * 1024;
    private UsConfigFormat.Snapshot? targetCache;
    private UsConfigFormat.Content? pendingContent;
    private int judgeQueued;
    private readonly byte[] targetScratch = new byte[ScratchBytes];   // main thread only

    private readonly GameSettings settings;
    private readonly string folder, handle;
    private readonly Action frameworkWrite;
    private long notifiedFailure = -1, messagedFailure = -1;
    internal SettingsSaveOwner Owner { get; } = new();
    internal GameSettingsPersistence(GameSettings settings, string folder, string handle, Action frameworkWrite)
    { this.settings = settings; this.folder = folder; this.handle = handle; this.frameworkWrite = frameworkWrite; }

    // RA-WRITER (block 2-B, REPORT-US-STATE N-9/G-2): Verse ScribeSaver.InitSaving() logs an error and
    // calls Scribe.ForceStop() whenever it is entered while another save/load session is active, closing
    // that foreign writer/saveStream (SafeSaver then drops the temp save file and rethrows). Only the
    // periodic pump had this gate, so every explicit entry - forced Flush, Retry, window close and the
    // synchronous candidate commit - could destroy a game save instead of only its own settings file.
    // Deferral keeps owner, generation and debounce deadline untouched, so the queued intent survives;
    // an atomic candidate is honestly rejected, never reported as queued or committed.
    private static bool ScribeSessionActive => Scribe.mode != LoadSaveMode.Inactive;

    internal void Queue() { if (!settings.IsConfigurationUnreadable) Owner.Edited(Time.realtimeSinceStartup); }
    internal void Tick()
    {
        RepairPublication();
        FlushPhysical();
        Owner.TickStatus(Time.realtimeSinceStartup);
    }
    internal void Flush(bool force = false, bool closing = false)
    {
        if (settings.IsConfigurationUnreadable) return;
        RepairPublication();
        FlushPhysical(force, closing);
    }
    // One outer Tick/Flush owns one publication attempt; physical saving never repairs recursively.
    private void FlushPhysical(bool force = false, bool closing = false)
    {
        if (settings.IsConfigurationUnreadable) return;
        // Active framework session: defer. No owner transition, so the pending generation and its
        // deadline survive and the idle pump (or the next legitimate entry) performs the same write.
        if (ScribeSessionActive) { if (closing) DeferClosingFlush(); return; }
        if (Owner.Flush(Time.realtimeSinceStartup, WritePhysical, force, closing)) QueueTargetRefresh();
        NotifyFailure();
    }
    /// <summary>
    /// A close that met a busy Scribe session keeps its retry instead of losing it: the owner parks one
    /// ticket on this generation - any pending generation, not only a Failed one - carrying the close's
    /// own forced meaning, and the next frame that may write spends it once. Arming is refused once that
    /// generation has spent or parked its retry, so repeated closes cannot multiply attempts, and the
    /// deferral is therefore recorded once per generation. Nothing is reported as flushed: if the process
    /// ends before such a frame, the generation is still dirty and Failed.
    /// </summary>
    private void DeferClosingFlush()
    {
        if (!Owner.DeferClosingRetry()) return;
        SqueakLog.SettingsSaveFailed(Owner.Generation, "ScribeBusyAtClose:RetryDeferredToNextSafeFrame");
    }
    // One diagnostic per generation, one player announcement per generation, and only once the owner has
    // no automatic attempt left: a lock that clears a frame later is a deferral, not lost work.
    private void NotifyFailure()
    {
        if (Owner.State != SettingsSaveState.Failed) return;
        long generation = Owner.Generation;
        if (notifiedFailure != generation)
        {
            notifiedFailure = generation;
            SqueakLog.SettingsSaveFailed(generation, Owner.Failure);
        }
        if (Owner.AutomaticRetryPending || messagedFailure == generation) return;
        messagedFailure = generation;
        Messages.Message("US.Settings.Save.Failed".Translate(), MessageTypeDefOf.RejectInput, false);
    }
    internal void Retry()
    {
        // Asking again is a new decision and a new report: the same generation may have to say so twice,
        // and a document that was refused is read from disk again rather than remembered.
        notifiedFailure = -1; messagedFailure = -1;
        Owner.Retry();
        Flush(true);
    }
    // The engine's own file rule (Verse LoadedModManager.GetSettingsFilename), so the guard inspects the
    // exact document both writers are about to replace, and both share this one verdict cache.
    private string TargetFile => Path.Combine(GenFilePaths.ConfigFolderPath,
        GenText.SanitizeFilename("Mod_" + folder + "_" + handle + ".xml"));
    // The only physical settings writer US drives from the save owner. The verdict is taken inside the
    // decided transaction and before anything is opened, because the framework writer truncates its
    // target during InitSaving: a check later would already have destroyed the file, a check earlier
    // would re-run on frames that have nothing to write. A refusal throws, so the owner keeps the
    // generation visible as Failed - retried on a bounded backoff only when the fault looked momentary.
    private void WritePhysical()
    {
        if (Refusal(VerifiedTarget(TargetFile)) is Exception refusal) throw refusal;
        Volatile.Write(ref targetCache, null);   // the engine truncates: no earlier verdict describes this file
        frameworkWrite();
    }
    private UsConfigFormat.Snapshot VerifiedTarget(string target)
    {
        var cached = Volatile.Read(ref targetCache);
        if (UsConfigFormat.Matches(cached, target, targetScratch)) return cached!;
        return Retarget(UsConfigFormat.Inspect(target));
    }
    private UsConfigFormat.Snapshot Retarget(UsConfigFormat.Snapshot fresh)
    {
        Volatile.Write(ref targetCache, fresh);
        return fresh;
    }
    /// <summary>
    /// The refresh points - initialization reached its ready step, or a write really landed. The main
    /// thread takes one short bounded sample and closes the handle before returning; above the bound, or
    /// when the content will not stay whole, there is nothing to pre-warm with and no old verdict is
    /// accepted instead. Parsing is what gets merged into the single background pass.
    /// </summary>
    internal void QueueTargetRefresh()
    {
        var content = UsConfigFormat.Sample(TargetFile);
        if (content == null) return;
        Volatile.Write(ref pendingContent, content);
        if (Interlocked.CompareExchange(ref judgeQueued, 1, 0) != 0) return;   // merged into the one task
        Task.Run(JudgePending);
    }
    private void JudgePending()
    {
        try
        {
            UsConfigFormat.Content? content;
            while ((content = Interlocked.Exchange(ref pendingContent, null)) != null)
                Volatile.Write(ref targetCache, UsConfigFormat.Judge(content));   // MemoryStream only
        }
        catch (Exception) { /* a lost pre-warm is only a lost optimization */ }
        finally
        {
            Interlocked.Exchange(ref judgeQueued, 0);
            // Content queued while this pass was ending must not be stranded without a reader.
            if (Volatile.Read(ref pendingContent) != null && Interlocked.CompareExchange(ref judgeQueued, 1, 0) == 0)
                Task.Run(JudgePending);
        }
    }
    // The writer-side half of the format lock: the load-side gate refuses what US read as an unsupported
    // marker, this refuses what is on disk now - a newer document, bytes that never parsed, a document
    // with no understood marker, or top-level content this build has no rule to carry. A genuinely absent
    // file stays writable. The thrown exception type is the failure class the save owner acts on: only
    // unreadable or locked bytes (IOException) describe something a later frame could find fixed; a
    // settled document (InvalidDataException) and any serializer or programming fault do not get an
    // automatic retry. Only a real forward/older discriminator is reported as a format fact.
    private static Exception? Refusal(UsConfigFormat.Snapshot verdict)
    {
        if (UsConfigFormat.AllowsRewrite(verdict.State)) return null;
        if (verdict.State is UsConfigFormat.DiskState.Future or UsConfigFormat.DiskState.Older)
            SqueakLog.ConfigurationUnsupported(verdict.Format);
        string reason = UsConfigFormat.Reason(verdict.State, verdict.Format);
        return UsConfigFormat.IsMomentary(verdict.State)
            ? new IOException(reason)
            : (Exception)new InvalidDataException(reason);
    }
    // F-05: publish/repair uses the narrow runtime entry only; it must not re-enter the full
    // Mod-level ApplyToRuntime surface during a save-owner repair.
    private void PublishConfiguration() => GameRuntime.PublishConfiguration(settings);
    private void RepairPublication()
    {
        if (Owner.PublicationPending && !Owner.RepairPublication(PublishConfiguration, out string failure))
            SqueakLog.PublicationRepairFailed(failure);
    }
    internal bool PersistBehaviorCandidate(string candidate)
    {
        if (settings.IsConfigurationUnreadable) return false;
        // Active framework session: reject the synchronous commit. Persist-before-adopt means memory is
        // not adopted and no publication is issued; the caller receives false with its own rejection
        // diagnostic and the debounce generation stays exactly as it was.
        if (ScribeSessionActive) return false;
        string target = TargetFile;
        bool committed = Owner.CommitAtomic(Time.realtimeSinceStartup, () =>
        {
            var verified = VerifiedTarget(target);
            if (Refusal(verified) is Exception refusal)
            {
                SqueakLog.BehaviorCandidateFailed(refusal.Message);
                return false;
            }
            bool written = settings.TryWriteBehaviorCandidate(target, candidate, staging =>
            {
                try
                {
                    Scribe.saver.InitSaving(staging, UsConfigFormat.RootKey);
                    var current = settings;
                    Scribe_Deep.Look(ref current, UsConfigFormat.SettingsKey);
                }
                finally { Scribe.saver.FinalizeSaving(); }
            }, out string failure, () =>
            {
                // The actual replace boundary, immediately before File.Replace/File.Move: the verdict is
                // reused only while the file is proved byte-identical to it, and anything else - changed,
                // vanished, appeared, unreadable, still growing, or above the retained bound - is
                // re-decided from a fresh pass. The check itself is never dropped.
                var now = UsConfigFormat.Matches(verified, target, targetScratch) ? verified : Retarget(UsConfigFormat.Inspect(target));
                if (Refusal(now) is Exception late) throw late;
                Volatile.Write(ref targetCache, null);
            });
            if (!written) SqueakLog.BehaviorCandidateFailed(failure);
            return written;
        }, out string commitFailure);
        if (!committed) SqueakLog.BehaviorCandidateFailed(commitFailure);
        else QueueTargetRefresh();   // the replacement is on disk: the old verdict is gone with it
        return committed;
    }
    internal bool TryCommitBehaviorSource(BehaviorDomain domain, string? source, out string diagnostic)
    {
        bool committed = settings.TryChangeBehaviorSource(domain, source, SqueakerRuntime.BehaviorSources, PersistBehaviorCandidate, out diagnostic);
        if (committed) Owner.PublishCommitted(PublishConfiguration, out diagnostic);
        return committed;
    }
    internal bool TryCommitBehaviorOverride(string family, string targetNamespace, string target, string child, string action,
        BehaviorValues values, out string diagnostic)
    {
        bool committed = settings.TryReplaceBehaviorOverride(family, targetNamespace, target, child, action, values,
            () => PersistBehaviorCandidate(settings.behaviorSourcesXml), out diagnostic);
        if (committed) Owner.PublishCommitted(PublishConfiguration, out diagnostic);
        return committed;
    }
}

public partial class GameSettings
{
    partial void PopulateBehaviorDirectory(ref BehaviorSourceDirectory directory) => directory = SqueakerRuntime.BehaviorSources;
}
