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

    internal static OfficialProduct? Instance { get; private set; }
    internal UsClient Client { get; }
    internal ProductCatalog? Catalog { get; private set; }
    internal bool IsReady => writer?.WindowWritable == true && Catalog?.Ready == true && Client.Ready;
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
        var harmony = new Harmony(PackageId + ".management");
        foreach (var type in new[] { typeof(Patch_Root_SettingsMaintenance), typeof(Patch_DebugTabMenu_Actions) })
        {
            try { harmony.CreateClassProcessor(type).Patch(); }
            catch (Exception error) when (SqueakLog.IsOrdinary(error))
            { SqueakLog.NativeEntryUnavailable(type.Name + ":" + error.GetType().Name); }
        }
        product.Subscribe();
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
            RaceDefinitionCatalog.CollectAndPublish();
            SqueakXenotypeCatalog.Refresh();

            if (!Authorized()) { Unavailable("SettingsAuthorityUnavailable"); return; }
            string folder = pack.FolderName;
            string target = GameSettingsPersistence.TargetFileFor(folder, Handle);
            var proof = UsConfigFormat.ProveForCommit(target);
            if (!UsConfigFormat.AllowsRewrite(proof.State))
            { Unavailable(UsConfigFormat.Reason(proof.State, proof.Format)); return; }
            UsConfigFormat.ValidateForLoad(proof);

            // GameSettings and the deep records are in the native Mod assembly. Keep the
            // exact old Class spelling and let Verse resolve it through the normal type list.
            var settings = proof.State == UsConfigFormat.DiskState.NewFile ? new GameSettings()
                : LoadedModManager.ReadModSettings<GameSettings>(folder, Handle);
            if (!double.IsFinite(settings.activity) || settings.activity <= 0
                || !float.IsFinite(settings.globalVolumeFactor) || settings.globalVolumeFactor is < 0 or > 1)
            { Unavailable("InvalidSystemProfile"); return; }

            // A malformed source document requires a fresh read on Retry, not an endless
            // publication retry with an unusable in-memory copy.
            _ = settings.ScopedSources(Catalog);
            var local = new GameSettingsPersistence(settings, folder, Handle,
                () => Authorized() && pack.FolderName == folder && ReferenceEquals(writer?.LocalSettings, settings), PackageId);
            local.InitializeLoadedProof(proof);
            writer = local;
            if (!local.WindowWritable) { writer = null; Unavailable("ConfigLoadedDocumentNotProven"); return; }
            local.SetHostWriteAvailability(static () => GameRuntime.IsOwnerThread && !LongEventHandler.ShouldWaitForEvent);
            SqueakLog.SettingsOrigin(local.LoadedFromFile ? SqueakSettingsOrigin.LoadedFromFile : SqueakSettingsOrigin.FreshCreated);
            RecoverWorkshopSelections(local, Catalog);
            // Validate after ID recovery but before the first persist-first refresh.
            // A bad file needs a new load on Retry, not publication of the same snapshot.
            string invalid = Catalog.Validate(settings.CaptureBehaviorConfiguration(), settings.EffectiveDistance, settings.devLoggingMode);
            if (invalid.Length != 0) { writer = null; Unavailable(invalid); return; }
            if (!settings.TryRefreshBehaviorSources(Catalog.BehaviorSources, local.AcceptStartupBehaviorCandidate, out string detail))
                SqueakLog.BehaviorRefreshPaused(detail);
            if (settings.ConsumeAppearanceRepair()) local.QueueStartupRepair();
            settings.ApplySettingsRuntimeSideEffects(false);
            Patch_DebugTabMenu_Actions.SetEnabled(settings.localizeDebugActions);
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
        else if (writer.WindowWritable) writer.Retry();
    }

    internal void Flush()
    {
        if (writer?.WindowWritable == true) writer.Flush(true);
    }

    internal IUsRuntimeSettings OpenSettings(Guid session) => IsReady && writer is { } local
        ? new SettingsSession(session, local.LocalSettings, local)
        : throw new InvalidOperationException("ManagementUnavailable");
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
