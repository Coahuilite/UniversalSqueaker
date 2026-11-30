using System;
using System.IO;
using RimWorld;
using UnityEngine;
using Verse;

namespace UniversalSqueaker;

/// <summary>1.6 serialization/notification adapter for the single neutral save owner.</summary>
internal sealed class GameSettingsPersistence
{
    private readonly GameSettings settings;
    private readonly string folder, handle;
    private readonly Action frameworkWrite;
    private long notifiedFailure = -1;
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
        if (ScribeSessionActive) return;
        Owner.Flush(Time.realtimeSinceStartup, WritePhysical, force, closing);
        if (Owner.State == SettingsSaveState.Failed && notifiedFailure != Owner.Generation)
        {
            notifiedFailure = Owner.Generation;
            SqueakLog.SettingsSaveFailed(Owner.Generation, Owner.Failure);
            Messages.Message("US.Settings.Save.Failed".Translate(), MessageTypeDefOf.RejectInput, false);
        }
    }
    internal void Retry() { Owner.Retry(); Flush(true); }
    // The engine's own file rule (Verse LoadedModManager.GetSettingsFilename), so the guard inspects
    // the exact document the framework writer is about to replace. Both writers share this one path.
    private string TargetFile => Path.Combine(GenFilePaths.ConfigFolderPath,
        GenText.SanitizeFilename("Mod_" + folder + "_" + handle + ".xml"));
    // The only physical settings writer US drives from the save owner. The forward-format verdict is
    // taken here, inside the transaction and before anything is opened: the framework writer truncates
    // its target during InitSaving, so a check any later would already have destroyed the file, and a
    // check any earlier would re-run on frames that have nothing to write. A refusal throws, so the
    // owner keeps the generation as Failed (no repeated disk work until a new edit or an explicit
    // retry) and reports it through the existing one-time failure channel.
    private void WritePhysical()
    {
        if (TargetRefusal(TargetFile) is string refusal) throw new InvalidDataException(refusal);
        frameworkWrite();
    }
    // The writer-side half of the format lock: the load-side gate refuses what US read as an unsupported
    // marker, this refuses what is actually on disk now - a newer document, bytes that never parsed, a
    // document with no understood marker, or top-level content this build has no rule to carry. A file
    // that is genuinely absent stays writable. It runs only inside a decided transaction, never on an
    // idle frame, and holds no cache: each real write re-reads the bytes it is about to replace.
    private static string? TargetRefusal(string target)
    {
        var state = UsConfigFormat.Assess(target, out int diskFormat);
        if (UsConfigFormat.AllowsRewrite(state)) return null;
        SqueakLog.ConfigurationUnsupported(diskFormat);
        return UsConfigFormat.Reason(state, diskFormat);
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
            // Same lock as the framework writer, plus a repeat immediately before the filesystem
            // commit: the staged candidate never replaces a document that turned out to be newer or
            // unreplayable while it was being serialized.
            if (TargetRefusal(target) is string refusal)
            {
                SqueakLog.BehaviorCandidateFailed(refusal);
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
            }, out string failure, () => { if (TargetRefusal(target) is string late) throw new InvalidDataException(late); });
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
