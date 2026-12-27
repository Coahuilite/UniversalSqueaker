using System;
using System.IO;
using RimWorld;
using Verse;

namespace UniversalSqueaker;

/// <summary>Native serialization/notification adapter for the single neutral save owner.</summary>
internal sealed class GameSettingsPersistence
{
#if US_OFFICIAL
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
    internal GameSettings LocalSettings => settings;
#if US_OFFICIAL
    internal string PackageId { get; }
    private readonly SettingsJournal journal;
    private Guid? session;
    private bool loadProofUnavailable;
    private bool carriedExternalChanges;
    private bool startupRepairPending;
    internal bool WindowWritable => hasAuthority() && !settings.IsConfigurationUnreadable && !loadProofUnavailable;
    internal bool AdvancedEditsNeedReload => carriedExternalChanges;
    internal bool HasPendingEdits(Guid token) => journal.HasSession(token);
    internal bool CanReplace(Func<SettingsJournal.ActionAddress, bool>? action = null,
        VoicePackSelectionRecord? selection = null)
        => WindowWritable && (selection != null || !carriedExternalChanges)
            && journal.CanReplace(committedDocument, action, selection);
    internal void RecoverActionKey(ActionTuningRecord row, string key) => journal.RecoverActionKey(row, key);
    internal System.Xml.XmlElement? ReadCommittedSettings() =>
        committedDocument?.Bytes is { } bytes ? journal.ReadSettings(bytes) : null;
#endif
    private long notifiedFailure = -1, messagedFailure = -1;
    internal SettingsSaveOwner Owner { get; } = new();
    internal GameSettingsPersistence(GameSettings settings, string folder, string handle, Func<bool> hasAuthority,
        string packageId = "")
    {
        this.settings = settings; this.folder = folder; this.handle = handle;
        this.hasAuthority = hasAuthority;
#if US_OFFICIAL
        PackageId = packageId;
        settings.BindPersistence(this);
        journal = new SettingsJournal(settings);
#endif
    }
    internal bool LoadedFromFile => settings.SettingsLoadedFromFile;

    internal void SetHostWriteAvailability(Func<bool> isSafe)
    {
        canWriteInHost = isSafe;
    }

#if US_OFFICIAL
    // A v1 load never creates a save request. Include startup repairs in the
    // baseline for discard and in the first player-authorized whole-file write.
    internal void QueueStartupRepair()
    {
        if (committedDocument?.State != UsConfigFormat.DiskState.Legacy) { Queue(); return; }
        journal.Confirm(Owner.Generation, new SettingsJournal.Snapshot(settings), saved: false);
        startupRepairPending = true;
    }

    internal bool AcceptStartupBehaviorCandidate(string candidate)
    {
        if (committedDocument?.State != UsConfigFormat.DiskState.Legacy) return PersistBehaviorCandidate(candidate);
        if (!WindowWritable || settings.ValidateBehaviorCandidate(candidate).Length != 0) return false;
        startupRepairPending = true;
        return true;
    }

    internal bool PublishInitial(out string diagnostic)
        => Owner.PublishCommitted(PublishConfiguration, out diagnostic);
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
#if US_OFFICIAL
        => QueueEdit(null);

    internal void QueueEdit(SettingsField? field, bool resetBasics = false)
#endif
    {
        if (!hasAuthority() || settings.IsConfigurationUnreadable) return;
        Owner.Edited(RealtimeSeconds);
#if US_OFFICIAL
        journal.Observe(settings, session, Owner.Generation, field, resetBasics);
#endif
    }

#if US_OFFICIAL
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
            if (PackageId != OfficialProduct.PackageId) return;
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
        RepairPublication();
        FlushPhysical();
        Owner.TickStatus(RealtimeSeconds);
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
        if (HostBusy) { if (closing) DeferClosingFlush(); return; }
        Owner.Flush(RealtimeSeconds, WriteDocument, force, closing);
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
#if US_OFFICIAL
        if (PackageId != OfficialProduct.PackageId) return;
#endif
        try { Messages.Message("US.Settings.Save.Failed".Translate(), MessageTypeDefOf.RejectInput, false); }
        catch (Exception error) { SqueakLog.SettingsSaveFailed(generation, "NoticeFailed:" + error.GetType().Name); }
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

#if US_OFFICIAL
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
#if US_OFFICIAL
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
#if US_OFFICIAL
        long writtenGeneration = Owner.Generation;
        var writtenBasic = new SettingsJournal.Snapshot(settings, writing: true);
        bool merge = !startupRepairPending;
        bool basicOnly = merge && journal.OnlyBasicEdits(writtenGeneration)
            && settings.StagedBehaviorSourcesXml == null && settings.StagedActionTuning == null;
        if (loadProofUnavailable)
            throw new InvalidDataException("ConfigLoadedDocumentNotProven");
        // An external advanced subtree carried through a basic edit was not adopted in memory.
        // A subsequent whole-document save must reload rather than overwrite that subtree.
        if (carriedExternalChanges && !basicOnly)
            throw new InvalidDataException("ConfigDocumentChangedSinceLoad");
        bool carry = false;
#else
        const bool merge = false;
#endif
        if (committedDocument != null && !UsConfigFormat.SameDocument(committedDocument, verified))
        {
#if US_OFFICIAL
            if (!basicOnly || committedDocument.Bytes == null || verified.Bytes == null
                || !SettingsJournal.CanCarryChangedDocument(committedDocument.Bytes, verified.Bytes))
#endif
                throw new InvalidDataException("ConfigDocumentChangedSinceLoad");
#if US_OFFICIAL
            UsConfigFormat.ValidateForLoad(verified);
            carry = true;
#endif
        }
        if (verified.State == UsConfigFormat.DiskState.Legacy && (committedDocument == null || !settings.SettingsLoadedFromFile))
            throw new InvalidDataException("ConfigLoadedDocumentNotProven");
        committedDocument ??= verified;
        // A narrow merge already retains the original wrapper and untouched subtrees.
        string? settingsClass = !merge && verified.State != UsConfigFormat.DiskState.NewFile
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
#if US_OFFICIAL
            var written = SettingsJournal.RequireWrittenBasic(candidate.Bytes!, writtenBasic);
            if (merge && verified.Bytes != null)
            {
                journal.PreserveUnedited(staging, verified, written, writtenGeneration, writtenBasic, settings.StagedBehaviorSourcesXml);
                candidate = UsConfigFormat.ProveForCommit(staging);
                if (candidate.State != UsConfigFormat.DiskState.Current)
                    throw new InvalidDataException("ConfigMergedDocumentInvalid");
                UsConfigFormat.ValidateForLoad(candidate);
            }
#endif
        }, () =>
        {
            if (verified.State == UsConfigFormat.DiskState.Legacy)
            {
                RequireAuthority();
                PreserveLegacyFile(target, verified);
            }
            var now = UsConfigFormat.ProveForCommit(target);
            if (Refusal(now) is Exception late) throw late;
            if (!UsConfigFormat.SameDocument(verified, now))
                throw new IOException("ConfigDocumentChangedBeforeCommit");
            // Serialization can re-enter the game. Recheck this writer’s original grant after
            // staging and final proof, immediately before the atomic replace or first move.
            RequireAuthority();
        }, targetExisted: verified.State != UsConfigFormat.DiskState.NewFile);
        committedDocument = candidate!;
#if US_OFFICIAL
        startupRepairPending = false;
        carriedExternalChanges |= carry;
        journal.Confirm(writtenGeneration, writtenBasic);
#endif
    }

    // Keep the original bytes with the same product identity. A failed replacement
    // can reuse its verified backup, but a previous migration must never be overwritten.
    private void PreserveLegacyFile(string target, UsConfigFormat.Snapshot original)
    {
        string backup = target + ".v1.bak";
        var existing = UsConfigFormat.ProveForCommit(backup);
        if (UsConfigFormat.SameDocument(original, existing)) return;
        if (existing.State != UsConfigFormat.DiskState.NewFile)
            backup = target + ".v1-" + Guid.NewGuid().ToString("N") + ".bak";
        UsAtomicConfigFile.Write(backup, staging =>
        {
            File.WriteAllBytes(staging, original.Bytes!);
            if (!UsConfigFormat.SameDocument(original, UsConfigFormat.ProveForCommit(staging)))
                throw new IOException("ConfigLegacyBackupMismatch");
        }, RequireAuthority, targetExisted: false);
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
#if US_OFFICIAL
        if (settings.RuntimeDomain == null) throw new InvalidDataException("SettingsDomainUnavailable");
#endif
        GameRuntime.PublishConfiguration(settings);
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
#if US_OFFICIAL
        commitFailure = settings.ValidateBehaviorCandidate(candidate);
        if (commitFailure.Length != 0) return false;
#endif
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
#if US_OFFICIAL
        if (settings.RuntimeDomain is not { } runtime || !runtime.OwnsTarget(domain.Family, domain.Namespace, domain.Target, domain.Child)
            || source != null && !runtime.OwnsSource(source))
        { diagnostic = "OutsideHostScope"; return false; }
        var directory = runtime.BehaviorSources;
#else
        var directory = SqueakerRuntime.BehaviorSources;
#endif
        string physicalFailure = "";
        bool committed = settings.TryChangeBehaviorSource(domain, source, directory,
            candidate => PersistBehaviorCandidate(candidate, out physicalFailure), out diagnostic);
        if (committed) Owner.PublishCommitted(PublishConfiguration, out diagnostic);
        // The source model sees only a yes/no commit. Tell the view when it must
        // reload the file, without forwarding a filesystem exception or path.
        else if (diagnostic == "BehaviorSourceCandidateRejected" && physicalFailure is
            "InvalidDataException:ConfigDocumentChangedSinceLoad" or "IOException:ConfigDocumentChangedBeforeCommit")
            diagnostic = "ConfigDocumentChangedSinceLoad";
        return committed;
    }
    internal bool TryCommitBehaviorOverride(string family, string targetNamespace, string target, string child, string action,
        BehaviorValues values, out string diagnostic)
    {
#if US_OFFICIAL
        if (settings.RuntimeDomain is not { } runtime || !runtime.OwnsAction(action)
            || (target == "" ? targetNamespace != "" || child != "" || family is not ("Pawn" or "Thing" or "WorldObject")
                : !runtime.OwnsTarget(family, targetNamespace, target, child)))
        { diagnostic = "OutsideHostScope"; return false; }
#endif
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
#if US_OFFICIAL
    private GameSettingsPersistence? persistence;
    internal ProductCatalog? RuntimeDomain => persistence?.PackageId == OfficialProduct.PackageId
        ? OfficialProduct.Instance?.Catalog : null;
    internal void BindPersistence(GameSettingsPersistence writer)
    {
        persistence = writer;
        // Never reuse a deserialization-time snapshot captured before ownership was known.
        publishedBehavior = null;
    }
    internal string ValidateBehaviorCandidate(string candidate)
    {
        if (RuntimeDomain is not { } runtime) return "SettingsDomainUnavailable";
        // Project the same rows that Scribe would see without adopting them, advancing
        // the live revision or sending a publication before the file commit.
        var draft = (GameSettings)MemberwiseClone();
        draft.behaviorSourcesXml = candidate;
        draft.actionTuning = StagedActionTuning ?? actionTuning;
        return runtime.Validate(draft.BuildBehaviorConfiguration(), draft.EffectiveDistance, draft.devLoggingMode);
    }
    partial void PopulateBehaviorDirectory(ref BehaviorSourceDirectory directory)
    {
        if (RuntimeDomain is { } runtime) directory = runtime.BehaviorSources;
    }
#else
    partial void PopulateBehaviorDirectory(ref BehaviorSourceDirectory directory) => directory = SqueakerRuntime.BehaviorSources;
#endif
}
