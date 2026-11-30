using System;
using System.IO;
using RimWorld;
using UnityEngine;
using Verse;

namespace UniversalSqueaker;

/// <summary>1.6 serialization/notification adapter for the single neutral save owner.</summary>
internal sealed class GameSettingsPersistence
{
    // Memoize a verdict about bytes, never permission to overwrite a path. Every prospective write
    // opens the target and compares those bytes again; a successful write needs no second file read.
    private const int ScratchBytes = 4 * 1024;
    private UsConfigFormat.Snapshot? targetProof;
    private byte[] targetScratch = new byte[ScratchBytes];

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
        Owner.Flush(Time.realtimeSinceStartup, WritePhysical, force, closing);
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
        if (Refusal(CurrentProof(TargetFile)) is Exception refusal) throw refusal;
        frameworkWrite();
    }
    internal void PrimeTargetProof()
    {
        if (!settings.IsConfigurationUnreadable)
            targetProof = UsConfigFormat.Prime(TargetFile, ref targetScratch);
    }
    /// <summary>
    /// The one look a transaction takes at the target: <see cref="UsConfigFormat.Prove"/> opens it once,
    /// reads and end-checks bounded content, and either hands back the retained verdict without parsing or
    /// judges the new content from that same buffer. The proof it returns is what the caller writes
    /// against, so nothing else has to be read beforehand or afterwards.
    /// </summary>
    private UsConfigFormat.Snapshot CurrentProof(string target)
    {
        var proof = UsConfigFormat.Prove(target, targetProof, ref targetScratch);
        targetProof = proof;
        return proof;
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
            var verified = CurrentProof(target);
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
                // The actual replace boundary, immediately before File.Replace/File.Move. The check is
                // never dropped: one more open proves whether the file still holds the bytes the accepted
                // verdict was judged from (equal means no XML at all), and anything else - changed,
                // vanished, appeared, unreadable, still growing, or above the retained bound - is
                // re-decided from that same single read.
                var now = UsConfigFormat.Prove(target, verified, ref targetScratch);
                if (Refusal(now) is Exception late) throw late;
                targetProof = now;   // reusable only if the next open proves the same exact bytes
            });
            if (!written) SqueakLog.BehaviorCandidateFailed(failure);
            return written;
        }, out string commitFailure);
        if (!committed) SqueakLog.BehaviorCandidateFailed(commitFailure);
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
