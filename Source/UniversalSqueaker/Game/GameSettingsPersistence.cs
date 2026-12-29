using System;
using System.IO;
using RimWorld;
using Verse;

namespace UniversalSqueaker;

public enum SettingsSaveState { Idle, Saving, Saved, Failed }

/// <summary>Thin native ModSettings persistence wrapper (SafeSaver.Save) with Scribe-busy deferral
/// and read-only refusal for future or unrecognized configuration formats.</summary>
internal sealed class GameSettingsPersistence
{
    private const double DebounceSeconds = 0.35;
    private const double SavedBannerSeconds = 2.0;
#if US_OFFICIAL
    private static double RealtimeSeconds => Waylith.Time.RealtimeSinceStartupAsDouble;
#else
    private static double RealtimeSeconds => UnityEngine.Time.realtimeSinceStartup;
#endif

    private readonly GameSettings settings;
    private readonly string folder, handle;
    private readonly Func<bool> hasAuthority;
    private Func<bool>? canWriteInHost;
    private double saveAt, statusUntil;

    internal GameSettings LocalSettings => settings;
    internal string PackageId { get; }
    internal bool LoadedFromFile => settings.SettingsLoadedFromFile;
    internal bool WindowWritable => hasAuthority() && !settings.IsConfigurationUnreadable;
    internal SettingsSaveState State { get; private set; }
    internal bool Dirty { get; private set; }
    internal bool Writing { get; private set; }
    internal bool PublicationPending { get; private set; }
    internal string Failure { get; private set; } = "";
    internal long Generation { get; private set; }
    internal long RequestCount { get; private set; }
    internal long PhysicalSaveCount { get; private set; }

    internal GameSettingsPersistence(GameSettings settings, string folder, string handle, Func<bool> hasAuthority,
        string packageId = "")
    {
        this.settings = settings;
        this.folder = folder;
        this.handle = handle;
        this.hasAuthority = hasAuthority;
        PackageId = packageId;
#if US_OFFICIAL
        settings.BindPersistence(this);
#endif
    }

    internal void SetHostWriteAvailability(Func<bool> isSafe) => canWriteInHost = isSafe;
    internal bool StatusVisible(double now) => State == SettingsSaveState.Failed || (State == SettingsSaveState.Saved && now <= statusUntil);
    private bool HostBusy => Scribe.mode != LoadSaveMode.Inactive || canWriteInHost?.Invoke() == false;

    internal void Queue()
    {
        if (!WindowWritable) return;
        Generation++;
        RequestCount++;
        Dirty = true;
        saveAt = RealtimeSeconds + DebounceSeconds;
    }

    internal bool PublishInitial(out string diagnostic) => TryPublish(out diagnostic);

    internal void PublishQueuedSettings()
    {
        if (!TryPublish(out string reason))
        {
            SqueakLog.PublicationRepairFailed(reason);
#if US_OFFICIAL
            if (PackageId != OfficialProduct.PackageId) return;
            try { Messages.Message("US.Basic.PublicationPending".Translate(), MessageTypeDefOf.RejectInput, false); }
            catch (Exception error) { SqueakLog.PublicationRepairFailed("NoticeFailed:" + error.GetType().Name); }
#endif
        }
    }

    private bool TryPublish(out string diagnostic)
    {
        diagnostic = "";
        if (!WindowWritable)
        {
            PublicationPending = true;
            diagnostic = "SettingsAuthorityUnavailable";
            return false;
        }
        try
        {
            GameRuntime.PublishConfiguration(settings);
            PublicationPending = false;
            return true;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            PublicationPending = true;
            diagnostic = error.GetType().Name + ":" + error.Message;
            return false;
        }
    }

    internal void Tick()
    {
        if (PublicationPending) TryPublish(out _);
        if (Dirty && RealtimeSeconds >= saveAt) Flush(force: false);
        if (State == SettingsSaveState.Saved && !Dirty && RealtimeSeconds > statusUntil)
            State = SettingsSaveState.Idle;
    }

    internal void Retry()
    {
        if (!WindowWritable) return;
        if (State == SettingsSaveState.Failed) Dirty = true;
        Flush(force: true);
    }

    internal void Flush(bool force = false)
    {
        if (!WindowWritable || Writing) return;
        if (PublicationPending) TryPublish(out _);
        if (!Dirty || (!force && RealtimeSeconds < saveAt) || HostBusy) return;
        WriteNative();
    }

    private bool WriteNative()
    {
        Writing = true;
        State = SettingsSaveState.Saving;
        try
        {
#if US_OFFICIAL
            LoadedModManager.WriteModSettings(folder, handle, settings);
#else
            string path = Path.Combine(GenFilePaths.ConfigFolderPath,
                GenText.SanitizeFilename("Mod_" + folder + "_" + handle + ".xml"));
            SafeSaver.Save(path, "SettingsBlock", () =>
            {
                var value = settings;
                Scribe_Deep.Look(ref value, "ModSettings");
            });
#endif
            Dirty = false;
            Failure = "";
            PhysicalSaveCount++;
            State = SettingsSaveState.Saved;
            statusUntil = RealtimeSeconds + SavedBannerSeconds;
            return true;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Dirty = false;
            State = SettingsSaveState.Failed;
            Failure = error.GetType().Name + ":" + error.Message;
            SqueakLog.SettingsSaveFailed(Generation, Failure);
#if US_OFFICIAL
            if (PackageId == OfficialProduct.PackageId)
            {
                try { Messages.Message("US.Settings.Save.Failed".Translate(), MessageTypeDefOf.RejectInput, false); }
                catch (Exception notice) { SqueakLog.SettingsSaveFailed(Generation, "NoticeFailed:" + notice.GetType().Name); }
            }
#endif
            return false;
        }
        finally { Writing = false; }
    }

    internal bool AcceptStartupBehaviorCandidate(string candidate) => PersistBehaviorCandidate(candidate, out _);

    private bool PersistBehaviorCandidate(string candidate, out string diagnostic)
    {
        diagnostic = "";
        if (!WindowWritable) { diagnostic = "SettingsAuthorityUnavailable"; return false; }
        if (HostBusy || Writing) { diagnostic = "SettingsWriterBusy"; return false; }
#if US_OFFICIAL
        diagnostic = settings.ValidateBehaviorCandidate(candidate);
        if (diagnostic.Length != 0) return false;
#endif
        bool saved = settings.WithStagedBehaviorCandidate(candidate, WriteNative);
        if (!saved) diagnostic = Failure.Length != 0 ? Failure : "SettingsSaveFailed";
        return saved;
    }

    internal bool TryCommitBehaviorSource(BehaviorDomain domain, string? sourceId, out string diagnostic)
    {
#if US_OFFICIAL
        if (settings.RuntimeDomain is not { } runtime) { diagnostic = "SettingsDomainUnavailable"; return false; }
        var directory = runtime.BehaviorSources;
#else
        var directory = SqueakerRuntime.BehaviorSources;
#endif
        string writeFailure = "";
        bool committed = settings.TryChangeBehaviorSource(domain, sourceId, directory,
            candidate => PersistBehaviorCandidate(candidate, out writeFailure), out diagnostic);
        if (committed)
        {
            Generation++;
            if (!TryPublish(out string pubFailure)) diagnostic = "Committed:" + pubFailure;
        }
        else if (writeFailure.Length != 0 && diagnostic == "BehaviorSourceCandidateRejected")
        {
            diagnostic = writeFailure;
        }
        return committed;
    }

    [Obsolete("Deprecated in 0.8.x; scheduled for removal in 0.9.x. Official edits use SettingsSession + Queue/PublishQueuedSettings.")]
    internal bool TryCommitBehaviorOverride(string family, string targetNamespace, string target, string child,
        string action, BehaviorValues values, out string diagnostic)
    {
#if US_OFFICIAL
        if (settings.RuntimeDomain is not { } runtime || !runtime.OwnsAction(action)
            || (target == "" ? targetNamespace != "" || child != "" || family is not ("Pawn" or "Thing" or "WorldObject")
                : !runtime.OwnsTarget(family, targetNamespace, target, child)))
        { diagnostic = "OutsideHostScope"; return false; }
#endif
        string writeFailure = "";
        bool committed = settings.TryReplaceBehaviorOverride(family, targetNamespace, target, child, action, values,
            () => PersistBehaviorCandidate(settings.behaviorSourcesXml, out writeFailure), out diagnostic);
        if (committed)
        {
            Generation++;
            if (!TryPublish(out string pubFailure)) diagnostic = "Committed:" + pubFailure;
        }
        else if (writeFailure.Length != 0 && diagnostic == "PlayerOverrideCandidateRejected")
        {
            diagnostic = writeFailure;
        }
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
        publishedBehavior = null;
    }
    internal string ValidateBehaviorCandidate(string candidate)
    {
        if (RuntimeDomain is not { } runtime) return "SettingsDomainUnavailable";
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
