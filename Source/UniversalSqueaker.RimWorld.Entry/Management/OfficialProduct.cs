using System;
using HarmonyLib;
using UniversalSqueaker.Hosting;
using UniversalSqueaker.Sdk;
using Verse;

namespace UniversalSqueaker;

// The native Mod keeps its original settings handle even when another package supplies the service.
internal sealed partial class OfficialProduct
{
    internal const string PackageId = UniversalSqueakerMod.PackageId;
    private const string Handle = "UniversalSqueakerMod";
    private readonly ModContentPack pack;
    private UsCatalog? available;
    private GameSettingsPersistence? writer;
    private string failure = "";
    private bool starting;
    private bool viewReady;
    private LoadedLanguage? viewLanguage;

    internal static OfficialProduct? Instance { get; private set; }
    internal UsClient Client { get; }
    internal ProductCatalog? Catalog { get; private set; }
    internal bool IsReady => viewReady && writer?.WindowWritable == true && Catalog?.Ready == true && Client.Ready;
    internal bool ViewUnavailable => writer != null && !viewReady && Catalog?.Ready == true;
    internal string Failure => IsReady ? "" : failure.Length != 0 ? failure : Client.Failure;
    internal bool MainMenuEntry => writer?.LocalSettings.showMainMenuEntry ?? true;
    internal bool OptionsEntry => writer?.LocalSettings.showOptionsEntry ?? true;
    internal OutputStatus EntryStatus => writer?.LocalSettings is { } s
        ? OutputStatus.From(s.enabled, s.globalVolumeFactor) : OutputStatus.From(false, 0f);
    internal bool SuggestPackAssignment => IsReady &&
        SqueakAudioPoolNotificationService.SuggestAssignment(writer!.LocalSettings, SqueakXenotypeCatalog.Current);

    private OfficialProduct(ModContentPack pack, UsHostBinding binding)
    {
        this.pack = pack;
        Client = new UsClient(binding);
    }

    internal static OfficialProduct? Start(ModContentPack pack, UsHostBinding binding)
    {
        if (!binding.IsAccepted || binding.PackageId != PackageId || !IsOfficial(pack)) return null;
        if (Instance != null) return ReferenceEquals(Instance.pack, pack) ? Instance : null;
        var product = new OfficialProduct(pack, binding);
        Instance = product;
        product.Subscribe();
        foreach (var type in new[] { typeof(Patch_Root_SettingsMaintenance), typeof(Patch_DebugTabMenu_Actions) })
        {
            try { new Harmony(PackageId + ".management").CreateClassProcessor(type).Patch(); }
            catch (Exception error) when (SqueakLog.IsOrdinary(error))
            { SqueakLog.NativeEntryUnavailable(type.Name + ":" + error.GetType().Name); }
        }
        return product;
    }

    private void Subscribe()
    {
        try
        {
            Client.OnCatalog(raw =>
            {
                available = raw;
                Initialize();
            });
        }
        catch (Exception error) when (SqueakLog.IsOrdinary(error))
        { Unavailable("SettingsCatalogUnavailable:" + error.GetType().Name); }
    }

    private static bool IsOfficial(ModContentPack content)
        => string.Equals(UsPackageIdentity.Of(content), PackageId, StringComparison.OrdinalIgnoreCase);

    // CanWrite rechecks this binding's exact assembly, running package and current delegation.
    private bool Authorized() => ReferenceEquals(Instance, this) && Client.CanWrite && IsOfficial(pack);

    private void Initialize()
    {
        if (starting || writer != null || available == null) return;
        starting = true;
        try
        {
            if (!Authorized()) { Unavailable("SettingsAuthorityUnavailable"); return; }
            if (!GameRuntime.IsOwnerThread || Scribe.mode != LoadSaveMode.Inactive)
            { Unavailable("SettingsWriterBusy"); return; }
            Catalog ??= new ProductCatalog(Client, available);

            if (!Authorized()) { Unavailable("SettingsAuthorityUnavailable"); return; }
            string folder = pack.FolderName;
            var settings = LoadedModManager.ReadModSettings<GameSettings>(folder, Handle);
            if (settings.IsConfigurationUnreadable)
            { Unavailable("UnsupportedSettingsFormat"); return; }
            if (!double.IsFinite(settings.activity) || settings.activity <= 0
                || !float.IsFinite(settings.globalVolumeFactor) || settings.globalVolumeFactor is < 0 or > 1)
            { Unavailable("InvalidSystemProfile"); return; }

            _ = settings.ScopedSources(Catalog);
            var local = new GameSettingsPersistence(settings, folder, Handle,
                () => Authorized() && pack.FolderName == folder && ReferenceEquals(writer?.LocalSettings, settings), PackageId);
            writer = local;
            local.SetHostWriteAvailability(static () => GameRuntime.IsOwnerThread && !LongEventHandler.ShouldWaitForEvent);
            SqueakLog.SettingsOrigin(local.LoadedFromFile ? SqueakSettingsOrigin.LoadedFromFile : SqueakSettingsOrigin.FreshCreated);
            RecoverWorkshopSelections(local, Catalog);
            string invalid = Catalog.Validate(settings.CaptureBehaviorConfiguration(), settings.EffectiveDistance, settings.devLoggingMode);
            if (invalid.Length != 0) { writer = null; Unavailable(invalid); return; }
            if (settings.behaviorSourcesXml.Length != 0)
            {
                try
                {
                    if (!settings.TryRefreshBehaviorSources(Catalog.BehaviorSources, local.AcceptStartupBehaviorCandidate, out string detail))
                        SqueakLog.BehaviorRefreshPaused(detail);
                }
                catch (Exception error) when (SqueakLog.IsOrdinary(error))
                { SqueakLog.BehaviorRefreshPaused(error.GetType().Name); }
            }
            if (settings.ConsumeAppearanceRepair()) local.Queue();
            GameSettingsMaintenance.Start(local);
            failure = "";
            if (!local.PublishInitial(out string reason)) Unavailable(reason);
        }
        catch (Exception error) when (SqueakLog.IsOrdinary(error))
        {
            writer = null;
            Unavailable("SettingsStartupFailed:" + error.GetType().Name);
        }
        finally { starting = false; }
        if (writer != null) InitializeView(writer.LocalSettings);
    }

    // The language object changes on a complete Verse reload, even if the same
    // language was selected again. Refresh after the service revalidated the
    // installation. Keep the writer, saved proof, pending edits and active snapshot.
    internal void RefreshLanguage()
    {
        if (viewReady && !ReferenceEquals(viewLanguage, LanguageDatabase.activeLanguage) &&
            writer != null && Client.Ready && Current.ProgramState == ProgramState.Entry && Current.Game == null)
            InitializeView(writer.LocalSettings, reloading: true);
    }

    // A failed view must not drop the writer, retry a file commit or unpublish
    // an autonomous configuration that the service has already accepted.
    private void InitializeView(GameSettings settings, bool reloading = false)
    {
        viewReady = false;
        try
        {
            if (reloading) RefreshAudioAvailability();
            VoicePackDirectory.Refresh(Catalog!.Packs);
            RaceDefinitionCatalog.CollectAndPublish();
            SqueakXenotypeCatalog.Refresh();
            if (!reloading)
            {
                settings.ApplySettingsRuntimeSideEffects(false);
                Patch_DebugTabMenu_Actions.SetEnabled(settings.localizeDebugActions);
            }
            viewLanguage = LanguageDatabase.activeLanguage;
            viewReady = true;
        }
        catch (Exception error) when (SqueakLog.IsOrdinary(error))
        {
            Unavailable("SettingsViewUnavailable:" + error.GetType().Name);
            LongEventHandler.ExecuteWhenFinished(() =>
            {
                if (viewReady) return;
                try { Messages.Message("US.Basic.ViewUnavailable".Translate(), RimWorld.MessageTypeDefOf.RejectInput, false); }
                catch (Exception notice) when (SqueakLog.IsOrdinary(notice))
                { SqueakLog.NativeEntryUnavailable("SettingsViewNoticeFailed:" + notice.GetType().Name); }
            });
        }
    }

    private void Unavailable(string reason)
    {
        failure = reason;
        SqueakLog.NativeEntryUnavailable(reason);
    }

    internal void Retry()
    {
        if (available == null && failure.Length != 0 && Client.Accepted) Subscribe();
        else if (writer == null) Initialize();
        else if (writer.WindowWritable)
        {
            if (!viewReady) InitializeView(writer.LocalSettings);
            if (writer.PublicationPending || writer.Dirty || writer.State == SettingsSaveState.Failed) writer.Retry();
        }
    }

    internal void Flush()
    {
        if (writer?.WindowWritable == true) writer.Flush(true);
    }

    // The initial catalog can predate native audio recovery. Update only availability
    // on the existing rows, without recreating the writer or resubmitting settings.
    private void RefreshAudioAvailability()
    {
        if (Catalog is not { } catalog) return;
        try
        {
            Client.OnCatalog(current =>
            {
                foreach (var pack in current.Packs)
                    if (catalog.FindPack(pack.Key) is { } known) known.HasAudio = pack.HasAudio;
                foreach (var row in VoicePackDirectory.Directory)
                    if (row.TryGetPackKey(out string key) && catalog.FindPack(key) is { } known)
                        row.HasBoundSounds = known.HasAudio;
            });
        }
        catch (Exception error) when (SqueakLog.IsOrdinary(error))
        { SqueakLog.NativeEntryUnavailable("AudioCatalogRefreshFailed:" + error.GetType().Name); }
    }

    internal IUsRuntimeSettings OpenSettings(Guid session)
    {
        if (!IsReady || writer is not { } local) throw new InvalidOperationException("ManagementUnavailable");
        RefreshAudioAvailability();
        return new SettingsSession(session, local.LocalSettings, local);
    }
}

internal static class GameRuntime
{
    internal static bool IsOwnerThread => UnityData.IsInMainThread;
    internal static void PublishConfiguration(GameSettings settings)
    {
        if (!IsOwnerThread) throw new InvalidOperationException("GameRuntimeOwnerThreadRequired");
        settings.PublishBehaviorConfiguration();
    }
}
