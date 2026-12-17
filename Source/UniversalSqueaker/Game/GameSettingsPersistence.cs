using System;
using System.IO;
using RimWorld;
using Verse;

namespace UniversalSqueaker;

/// <summary>Native serialization/notification adapter for the single neutral save owner.</summary>
internal sealed class GameSettingsPersistence
{
#if US_SPLIT_KERNEL && US_RW17
    private static double RealtimeSeconds => Waylith.Time.RealtimeSinceStartupAsDouble;
#else
    private static double RealtimeSeconds => UnityEngine.Time.realtimeSinceStartup;
#endif

    // The last actual committed document or the originally loaded document. A later read may
    // disprove this baseline but must never silently redefine it.
    private UsConfigFormat.Snapshot? committedDocument;

    private readonly GameSettings settings;
    private readonly string folder, handle;
    private Func<bool>? canWriteInHost;
    private readonly Func<bool> hasAuthority;
    private readonly GameSettingsPersistence[]? localWriters;
    internal GameSettings LocalSettings => settings;
#if US_SPLIT_KERNEL
    private readonly SettingsJournal journal;
    private Guid? session;
    private bool loadProofUnavailable;
    private bool carriedExternalChanges;
    internal bool WindowWritable => hasAuthority() && !settings.IsConfigurationUnreadable && !loadProofUnavailable;
    internal bool HasPendingEdits(Guid token) => journal.HasSession(token);
#endif
    private long notifiedFailure = -1, messagedFailure = -1;
    internal SettingsSaveOwner Owner { get; } = new();
#if !US_SPLIT_KERNEL
    // Offline fixtures have a single native owner and no process election.
    internal GameSettingsPersistence(GameSettings settings, string folder, string handle)
        : this(settings, folder, handle, static () => true) { }
#endif
    internal GameSettingsPersistence(GameSettings settings, string folder, string handle, Func<bool> hasAuthority)
    {
        this.settings = settings; this.folder = folder; this.handle = handle;
        this.hasAuthority = hasAuthority;
#if US_SPLIT_KERNEL
        journal = new SettingsJournal(settings);
#endif
    }
    // A composite drives each local journal through the existing process maintenance pump.
    // Its own runtime settings must never become a filesystem target.
    internal bool LoadedFromFile => localWriters == null ? settings.SettingsLoadedFromFile
        : Array.Exists(localWriters, local => local.settings.SettingsLoadedFromFile);

    internal GameSettingsPersistence(GameSettings settings, GameSettingsPersistence[] writers)
        : this(settings, "", "", static () => false) => localWriters = writers;

    internal void SetHostWriteAvailability(Func<bool> isSafe)
    {
        canWriteInHost = isSafe;
        if (localWriters != null)
            foreach (var local in localWriters) local.SetHostWriteAvailability(isSafe);
    }

#if US_SPLIT_KERNEL
    internal void QueueHostSelection()
    {
        RequireAuthority();
        Queue();
        PublishQueuedSettings();
    }
#endif

    private void RequireAuthority()
    {
        if (!hasAuthority()) throw new InvalidDataException("StaleSettingsAuthority");
    }

    // RA-WRITER (block 2-B, REPORT-US-STATE N-9/G-2): Verse ScribeSaver.InitSaving() logs an error and
    // calls Scribe.ForceStop() whenever it is entered while another save/load session is active, closing
    // that foreign writer/saveStream (SafeSaver then drops the temp save file and rethrows). Only the
    // periodic pump had this gate, so every explicit entry - forced Flush, Retry, window close and the
    // synchronous candidate commit - could destroy a game save instead of only its own settings file.
    // Deferral keeps owner, generation and debounce deadline untouched, so the queued intent survives;
    // an atomic candidate is honestly rejected, never reported as queued or committed.
    private bool HostBusy => Scribe.mode != LoadSaveMode.Inactive || canWriteInHost?.Invoke() == false;

    internal void Queue()
    {
        if (!hasAuthority() || settings.IsConfigurationUnreadable) return;
        Owner.Edited(RealtimeSeconds);
#if US_SPLIT_KERNEL
        journal.Observe(settings, session, Owner.Generation);
#endif
    }

#if US_SPLIT_KERNEL
    internal bool TryQueueBehaviorOverride(string family, string targetNamespace, string target, string child, string action,
        BehaviorValues values, out string diagnostic)
    {
        if (!WindowWritable) { diagnostic = "SettingsAuthorityUnavailable"; return false; }
        if (!settings.TryReplaceBehaviorOverride(family, targetNamespace, target, child, action, values,
            () => true, out diagnostic)) return false;
        Owner.Edited(RealtimeSeconds);
        journal.Observe(settings, null, Owner.Generation,
            new SettingsJournal.ActionAddress(family, targetNamespace, family == "Pawn" ? "" : target,
                family == "Pawn" ? target : "", child, action));
        Owner.PublishQueued(PublishConfiguration, out diagnostic);
        return true;
    }

    internal void EditFromWindow(Guid token, Action edit)
    {
        if (!WindowWritable) return;
        var previous = session;
        session = token;
        try { edit(); }
        finally { session = previous; }
    }

    internal void PublishQueuedSettings()
    {
        if (!Owner.PublishQueued(PublishConfiguration, out string reason))
        {
            SqueakLog.PublicationRepairFailed(reason);
            try { Messages.Message("US.Basic.PublicationPending".Translate(), MessageTypeDefOf.RejectInput, false); }
            catch (Exception error) { SqueakLog.PublicationRepairFailed("NoticeFailed:" + error.GetType().Name); }
        }
    }

    internal bool TryCommitForClose(Guid token, bool retry, out string reason)
    {
        reason = "";
        if (!journal.HasSession(token)) return true;
        if (HostBusy || Owner.Writing) { reason = "SettingsWriterBusy"; return false; }
        if (retry) Owner.Retry();
        Flush(true, true);
        if (!journal.HasSession(token))
        {
            if (Owner.PublicationPending) reason = "Committed:RuntimePublishPending";
            return true;
        }
        reason = Owner.Failure.Length != 0 ? Owner.Failure : "SettingsWriterBusy";
        return false;
    }

    internal bool TryDiscardWindow(Guid token, out string reason)
    {
        reason = "";
        if (!journal.HasSession(token)) return true;
        // Only an in-progress transaction owned by US can suspend this decision. Foreign Scribe
        // activity and disk failure must not prevent an in-memory discard.
        if (Owner.Writing) { reason = "SettingsWriteInProgress"; return false; }
        journal.Discard(token, settings);
        Owner.ReconcileAfterDiscard(journal.Remaining, RealtimeSeconds);
        if (!Owner.PublishDiscarded(PublishConfiguration, out reason))
            SqueakLog.PublicationRepairFailed(reason);
        return true;
    }
#endif
    internal void Tick()
    {
        if (localWriters != null)
        {
            foreach (var local in localWriters) local.Tick();
            return;
        }
        RepairPublication();
        FlushPhysical();
        Owner.TickStatus(RealtimeSeconds);
    }
    internal void Flush(bool force = false, bool closing = false)
    {
        if (localWriters != null)
        {
            foreach (var local in localWriters) local.Flush(force, closing);
            return;
        }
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
        if (HostBusy) { if (closing) DeferClosingFlush(); return; }
        Owner.Flush(RealtimeSeconds, WritePhysical, force, closing);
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
    internal static string TargetFileFor(string folder, string handle) => Path.Combine(GenFilePaths.ConfigFolderPath,
        GenText.SanitizeFilename("Mod_" + folder + "_" + handle + ".xml"));
    private string TargetFile => TargetFileFor(folder, handle);
    private void WritePhysical() => WriteDocument();

#if US_SPLIT_KERNEL
    internal void InitializeLoadedProof(UsConfigFormat.Snapshot before)
    {
        var after = UsConfigFormat.ProveForCommit(TargetFile);
        if (UsConfigFormat.SameDocument(before, after) && UsConfigFormat.AllowsRewrite(after.State)
            && (after.State == UsConfigFormat.DiskState.NewFile ? !settings.SettingsLoadedFromFile : settings.SettingsLoadedFromFile))
            committedDocument = after;
        else
            loadProofUnavailable = true;
    }
#endif
    internal void PrimeTargetProof()
    {
        if (!hasAuthority()) return;
#if US_SPLIT_KERNEL
        // The load boundary has proved (or declined to prove) the initial document.
        if (loadProofUnavailable) return;
#endif
        if (settings.IsConfigurationUnreadable || committedDocument != null) return;
        var proof = UsConfigFormat.ProveForCommit(TargetFile);
        if (UsConfigFormat.AllowsRewrite(proof.State))
            committedDocument = proof;
    }

    // Ordinary and persist-first writes use the identical physical transaction. No framework pass
    // opens the official path for writing. The committed snapshot is advanced only after Replace/Move.
    private void WriteDocument()
    {
        RequireAuthority();
        if (HostBusy) throw new IOException("SettingsWriterBusy");
        string target = TargetFile;
        var verified = UsConfigFormat.ProveForCommit(target);
        if (Refusal(verified) is Exception refusal) throw refusal;
#if US_SPLIT_KERNEL
        long writtenGeneration = Owner.Generation;
        var writtenBasic = new SettingsJournal.Snapshot(settings, writing: true);
        bool basicOnly = journal.OnlyBasicEdits(writtenGeneration) && settings.StagedBehaviorSourcesXml == null && settings.StagedActionTuning == null;
        if (loadProofUnavailable)
            throw new InvalidDataException("ConfigLoadedDocumentNotProven");
        // An external advanced subtree carried through a basic edit was not adopted in memory.
        // A subsequent whole-document save must reload rather than overwrite that subtree.
        if (carriedExternalChanges && !basicOnly)
            throw new InvalidDataException("ConfigDocumentChangedSinceLoad");
        bool carry = false;
#else
        const bool basicOnly = false;
#endif
        if (committedDocument != null && !UsConfigFormat.SameDocument(committedDocument, verified))
        {
#if US_SPLIT_KERNEL
            if (!basicOnly || committedDocument.Bytes == null || verified.Bytes == null
                || !SettingsJournal.CanCarryChangedDocument(committedDocument.Bytes, verified.Bytes))
#endif
                throw new InvalidDataException("ConfigDocumentChangedSinceLoad");
#if US_SPLIT_KERNEL
            carry = true;
#endif
        }
        committedDocument ??= verified;
        // A narrow merge already retains the original wrapper and untouched subtrees.
        string? settingsClass = !basicOnly && verified.State == UsConfigFormat.DiskState.Current
            ? UsConfigFormat.ValidateAndReadSettingsClass(verified) : null;
        UsConfigFormat.Snapshot? candidate = null;
        UsAtomicConfigFile.Write(target, staging =>
        {
            // Do not finalize a session if InitSaving itself failed. The native saver cleans up
            // that failure; subsequent successful initialization is owned by this call.
            Scribe.saver.InitSaving(staging, UsConfigFormat.RootKey);
            try
            {
                // Scribe_Deep catches ExposeData exceptions and can leave a well-formed partial
                // settings element. This exact known root must propagate the real failure.
                if (!Scribe.EnterNode(UsConfigFormat.SettingsKey))
                    throw new IOException("SettingsNodeUnavailable");
                try
                {
                    if (settingsClass != null) Scribe.saver.WriteAttribute("Class", settingsClass);
                    settings.ExposeData();
                }
                finally { Scribe.ExitNode(); }
            }
            finally
            {
                if (Scribe.mode == LoadSaveMode.Saving) Scribe.saver.FinalizeSaving();
            }
            candidate = UsConfigFormat.ProveForCommit(staging);
            if (candidate.State != UsConfigFormat.DiskState.Current)
                throw new InvalidDataException("ConfigStagedDocumentInvalid");
            if (UsConfigFormat.ValidateAndReadSettingsClass(candidate) != settingsClass)
                throw new InvalidDataException("ConfigStagedSettingsClassMismatch");
#if US_SPLIT_KERNEL
            SettingsJournal.RequireWrittenBasic(candidate.Bytes!, writtenBasic);
            if (basicOnly
                && verified.State == UsConfigFormat.DiskState.Current && verified.Bytes != null)
            {
                journal.PreserveUnedited(staging, verified.Bytes, writtenGeneration);
                candidate = UsConfigFormat.ProveForCommit(staging);
                if (candidate.State != UsConfigFormat.DiskState.Current)
                    throw new InvalidDataException("ConfigMergedDocumentInvalid");
            }
#endif
        }, () =>
        {
            var now = UsConfigFormat.ProveForCommit(target);
            if (Refusal(now) is Exception late) throw late;
            if (!UsConfigFormat.SameDocument(verified, now))
                throw new IOException("ConfigDocumentChangedBeforeCommit");
            // Serialization can re-enter the game. Recheck this writer’s original grant after
            // staging and final proof, immediately before the atomic replace or first move.
            RequireAuthority();
        }, targetExisted: verified.State != UsConfigFormat.DiskState.NewFile);
        committedDocument = candidate!;
#if US_SPLIT_KERNEL
        carriedExternalChanges |= carry;
        journal.Confirm(writtenGeneration, writtenBasic);
#endif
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
    private void PublishConfiguration()
    {
        RequireAuthority();
#if US_SPLIT_KERNEL
        if (!ReferenceEquals(settings, KernelComposition.Settings)) KernelComposition.MergeHostSettings();
        GameRuntime.PublishConfiguration(KernelComposition.Settings);
#else
        GameRuntime.PublishConfiguration(settings);
#endif
    }
    private void RepairPublication()
    {
        if (Owner.PublicationPending && !Owner.RepairPublication(PublishConfiguration, out string failure))
            SqueakLog.PublicationRepairFailed(failure);
    }
    internal bool PersistBehaviorCandidate(string candidate)
        => PersistBehaviorCandidate(candidate, out _);

    private bool PersistBehaviorCandidate(string candidate, out string commitFailure)
    {
        commitFailure = "";
        if (!hasAuthority()) { commitFailure = "StaleSettingsAuthority"; return false; }
        if (settings.IsConfigurationUnreadable) { commitFailure = "ConfigurationUnreadable"; return false; }
        // Active framework session: reject the synchronous commit. Persist-before-adopt means memory is
        // not adopted and no publication is issued; the caller receives false with its own rejection
        // diagnostic and the debounce generation stays exactly as it was.
        if (HostBusy) { commitFailure = "SettingsWriterBusy"; return false; }
        bool committed = Owner.CommitAtomic(RealtimeSeconds, () =>
            settings.WithStagedBehaviorCandidate(candidate, () =>
            {
                WriteDocument();
                return true;
            }), out commitFailure);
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
        string physicalFailure = "";
        bool committed = settings.TryReplaceBehaviorOverride(family, targetNamespace, target, child, action, values,
            () => PersistBehaviorCandidate(settings.behaviorSourcesXml, out physicalFailure), out diagnostic);
        if (committed) Owner.PublishCommitted(PublishConfiguration, out diagnostic);
        else if (physicalFailure.Length != 0 && diagnostic == "PlayerOverrideCandidateRejected")
            diagnostic = physicalFailure;
        return committed;
    }
}

public partial class GameSettings
{
    partial void PopulateBehaviorDirectory(ref BehaviorSourceDirectory directory) => directory = SqueakerRuntime.BehaviorSources;
}
