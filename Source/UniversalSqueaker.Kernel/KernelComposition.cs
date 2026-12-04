extern alias author;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Xml;
using HarmonyLib;
using RimWorld;
using Verse;
using A = author::UniversalSqueaker;

namespace UniversalSqueaker;

// The production owner belongs to the elected Kernel. The original Mod folder/handle are
// supplied by the discovery entry, not inferred from the directory that supplied these bytes.
internal sealed class KernelComposition : A.INativeKernel
{
    internal const string PackageId = "coahuilite.universalsqueaker";
    internal static KernelComposition? Instance { get; private set; }
    internal static GameSettings Settings { get; private set; } = null!;
    private readonly GameSettingsPersistence persistence;
    private SqueakXenotypeCatalogSnapshot? projectedCatalog;
    private BehaviorConfiguration? projectedConfiguration;
    private bool projectedBiotech;
    private SqueakVoicePackMode projectedMode;
    private IReadOnlyList<A.BasicDomain> projectedDomains = Array.Empty<A.BasicDomain>();
    private static Harmony? harmony;
    private static volatile bool resolvingKnownExposables;
    private KernelComposition(GameSettingsPersistence persistence) { this.persistence = persistence; }

    // Exactly one entry verified by the trusted preflight. K cannot infer configuration identity
    // from its own assembly location.
    internal static A.INativeKernel Attach(string folder, string handle, Assembly core, Assembly contracts, Action<int, string> emit)
    {
        if (Instance != null) throw new InvalidOperationException("US Kernel already attached");
        if (!ReferenceEquals(core, typeof(CoreActions).Assembly)
            || !ReferenceEquals(contracts, typeof(A.INativeKernel).Assembly))
            throw new InvalidOperationException("US binding identity mismatch");
        A.DiscoveryRuntime.LogEmit = emit;
        var initialDocument = UsConfigFormat.ProveForCommit(GameSettingsPersistence.TargetFileFor(folder, handle));
        harmony = new Harmony(PackageId + ".kernel");
        try
        {
            InstallKnownExposableResolution(harmony);
            Settings = LoadedModManager.ReadModSettings<GameSettings>(folder, handle);
        }
        catch { Fail("KernelSettingsLoadFailed"); throw; }
        KernelComposition instance;
        try
        {
            instance = new KernelComposition(new GameSettingsPersistence(Settings, folder, handle));
            instance.persistence.InitializeLoadedProof(initialDocument);
            Instance = instance;
            A.DiscoveryRuntime.Kernel = instance;
            GameBootstrap.Start(harmony, Settings, instance.persistence);
        }
        catch { Fail("KernelAttachFailed"); throw; }
        if (A.DiscoveryRuntime.Kernel == null) throw new InvalidOperationException(A.DiscoveryRuntime.Failure);
        return instance;
    }

    // The native deep reader resolves even an omitted Class through GenTypes, whose active
    // assembly list does not include the authenticated, non-scanned Kernel. Keep this resolution
    // available for its entire lifetime, including VF1 reads after settings and native startup.
    private static void InstallKnownExposableResolution(Harmony owner)
    {
        var original = AccessTools.Method(typeof(BackCompatibility), nameof(BackCompatibility.GetBackCompatibleType),
            new[] { typeof(Type), typeof(string), typeof(XmlNode) })
            ?? throw new MissingMethodException(nameof(BackCompatibility.GetBackCompatibleType));
        var postfix = AccessTools.Method(typeof(KernelComposition), nameof(ResolveKnownExposableType))
            ?? throw new MissingMethodException(nameof(ResolveKnownExposableType));
        owner.Patch(original, postfix: new HarmonyMethod(postfix));
        resolvingKnownExposables = true;
    }

    private static void ResolveKnownExposableType(Type baseType, string providedClassName, ref Type? __result)
    {
        // Return only a concrete Type already supplied by the native reader, never a type
        // discovered by an arbitrary XML class name or a type owned by another assembly.
        if (!resolvingKnownExposables || Scribe.mode != LoadSaveMode.LoadingVars || __result != null
            || !ReferenceEquals(baseType.Assembly, typeof(KernelComposition).Assembly)
            || !typeof(IExposable).IsAssignableFrom(baseType) || baseType.IsAbstract || baseType.ContainsGenericParameters
            || !string.Equals(providedClassName, baseType.FullName, StringComparison.OrdinalIgnoreCase)) return;
        __result = baseType;
    }

    internal static void ReadyToServe() { A.DiscoveryRuntime.Failure = ""; A.DiscoveryRuntime.Ready = true; }
    internal static void Fail(string reason)
    {
        resolvingKnownExposables = false;
        A.DiscoveryRuntime.Ready = false;
        A.DiscoveryRuntime.Kernel = null;
        A.DiscoveryRuntime.Failure = reason;
        try { harmony?.UnpatchAll(PackageId + ".kernel"); }
        catch (Exception error) { ReportFailure("KernelUnpatchFailed:" + error.GetType().Name); }
        ReportFailure(reason);
    }
    private static void ReportFailure(string reason)
    {
        try { A.DiscoveryRuntime.LogEmit?.Invoke(2, "usdiag US Kernel: " + reason); }
        catch (Exception) { /* A failed diagnostic must not re-enter startup. */ }
    }
    internal void QueueSettingsSave() => persistence.Queue();
    internal void PublishQueuedSettings() => persistence.PublishQueuedSettings();

    public void Spawn(NativeCompSqueaker comp) => PawnCompRuntime.For(comp).PostSpawnSetup(false);
    public void Destroy(NativeCompSqueaker comp, Map map) => PawnCompRuntime.For(comp).PostDestroy(DestroyMode.Vanish, map);
    public void Tick(NativeCompSqueaker comp) => PawnCompRuntime.For(comp).CompTick();
    public void Reset() => SqueakerRuntime.ResetSession();
    public void Ready(Game game) => SqueakerRuntime.WorldReady(game);
    public bool Declare(A.Authoring.NotificationContract contract) => SqueakerRuntime.DeclareNotification(ContractAdapter.Notification(contract));
    public bool Notify(Pawn pawn, string action) => SqueakerRuntime.TryProcessDeclaredNotification(pawn, action);

    public A.BehaviorOverrideResult QueueOverride(string family, string targetNamespace, string target, string child,
        string action, A.BehaviorValues values, out string diagnostic)
        => Override(false, family, targetNamespace, target, child, action, values, out diagnostic);

    public A.BehaviorOverrideResult CommitOverride(string family, string targetNamespace, string target, string child,
        string action, A.BehaviorValues values, out string diagnostic)
        => Override(true, family, targetNamespace, target, child, action, values, out diagnostic);

    private A.BehaviorOverrideResult Override(bool commit, string family, string targetNamespace, string target,
        string child, string action, A.BehaviorValues values, out string diagnostic)
    {
        if (!GameRuntime.IsOwnerThread)
        {
            diagnostic = "GameRuntimeOwnerThreadRequired";
            return A.BehaviorOverrideResult.Rejected;
        }
        if (family == null || targetNamespace == null || target == null || child == null || action == null
            || values == null || values.ResponseParameters == null || values.ResponseEnabled == null || values.Participation == null)
        {
            diagnostic = "InvalidPlayerOverride";
            return A.BehaviorOverrideResult.Rejected;
        }
        var adapted = ContractAdapter.Values(values);
        if (commit)
            return persistence.TryCommitBehaviorOverride(family, targetNamespace, target, child, action, adapted, out diagnostic)
                ? A.BehaviorOverrideResult.Committed : A.BehaviorOverrideResult.Rejected;
        return persistence.TryQueueBehaviorOverride(family, targetNamespace, target, child, action, adapted, out diagnostic)
            ? A.BehaviorOverrideResult.Queued : A.BehaviorOverrideResult.Rejected;
    }

    public bool MainMenuEntry => Settings.showMainMenuEntry;
    public bool OptionsEntry => Settings.showOptionsEntry;
    public float Volume => Settings.globalVolumeFactor;
    public bool ConfigurationReadable => !Settings.IsConfigurationUnreadable;
    public IReadOnlyList<A.BasicDomain> Domains()
    {
        var catalog = SqueakXenotypeCatalog.Current;
        var configuration = Settings.CaptureBehaviorConfiguration();
        if (ReferenceEquals(catalog, projectedCatalog) && ReferenceEquals(configuration, projectedConfiguration)
            && projectedBiotech == ModsConfig.BiotechActive && projectedMode == Settings.voicePackMode) return projectedDomains;
        var domains = new HashSet<Tuple<string, string>>();
        foreach (var pack in catalog.PackByKey.Values)
        {
            domains.Add(Tuple.Create(pack.raceDefName, ""));
            if (pack.scope == SqueakVoicePackScope.Xenotype)
                domains.Add(Tuple.Create(pack.raceDefName, pack.targetDefName));
        }
        foreach (string race in SqueakFallbackProfileStore.SupportedRaceDefNames()) domains.Add(Tuple.Create(race, ""));
        foreach (var selection in Settings.voicePackSelections)
        {
            if (selection.raceDefName.Length == 0) continue;
            domains.Add(Tuple.Create(selection.raceDefName, ""));
            if (selection.scope == SqueakVoicePackScope.Xenotype && selection.xenotypeDefName.Length > 0)
                domains.Add(Tuple.Create(selection.raceDefName, selection.xenotypeDefName));
        }
        projectedDomains = domains.OrderBy(domain => domain.Item1, StringComparer.Ordinal).ThenBy(domain => domain.Item2, StringComparer.Ordinal)
            .Select(domain => ProjectDomain(domain.Item1, domain.Item2)).ToArray();
        projectedCatalog = catalog;
        projectedConfiguration = configuration;
        projectedBiotech = ModsConfig.BiotechActive;
        projectedMode = Settings.voicePackMode;
        return projectedDomains;
    }

    private static A.BasicDomain ProjectDomain(string race, string child)
    {
        var catalog = SqueakXenotypeCatalog.Current;
        var scope = child.Length == 0 ? SqueakVoicePackScope.Race : SqueakVoicePackScope.Xenotype;
        var status = Settings.GetVoicePackSelectionStatus(scope, race, child);
        var nativeRace = DefDatabase<ThingDef>.GetNamedSilentFail(race);
        bool raceAvailable = nativeRace?.race != null && nativeRace.thingClass != null && typeof(Pawn).IsAssignableFrom(nativeRace.thingClass);
        bool childAvailable = child.Length == 0 || ModsConfig.BiotechActive && catalog.XenotypeByDefName.ContainsKey(child);
        bool editable = raceAvailable && childAvailable && !Settings.IsConfigurationUnreadable;
        string label = raceAvailable ? nativeRace!.LabelCap.ToString() : race;
        if (child.Length != 0)
            label += " / " + (catalog.XenotypeByDefName.TryGetValue(child, out var definition) ? definition.LabelCap.ToString() : child);
        var packs = new List<A.BasicPack>();
        foreach (var pack in catalog.GetVoicePackDomainPacks(scope, child.Length == 0 ? race : child))
            if (pack.raceDefName == race && pack.TryGetPackKey(out string key))
                packs.Add(new A.BasicPack(key, pack.LabelCap, status.EnabledKeys.Contains(key, StringComparer.Ordinal), editable));
        foreach (string missing in status.EnabledKeys.Where(key => !packs.Any(pack => pack.Key == key)))
            packs.Add(new A.BasicPack(missing, missing, true, false));
        string state = (!raceAvailable ? "US.B.Unavailable" : status.State switch
        {
            SqueakVoicePackDomainState.Dormant => "US.B.Dormant",
            SqueakVoicePackDomainState.TargetUnavailable => "US.B.Unavailable",
            SqueakVoicePackDomainState.Orphan => "US.B.Orphan",
            _ => "US.Basic.Available"
        }).Translate().ToString();
        if (status.EnabledKeys.Count == 0) state += " · " + "US.Basic.NoSelection".Translate();
        state += " · " + ("US.Tuning.Mode." + Settings.voicePackMode).Translate();
        return new A.BasicDomain(race, child, label, state, editable, packs);
    }

    public void SetVolume(Guid session, float value)
        => persistence.EditFromWindow(session, () => Settings.SetGlobalVolume(value));

    public bool SetPack(Guid session, string race, string child, string key, bool enabled)
    {
        var domain = ProjectDomain(race, child);
        var found = domain.Packs.FirstOrDefault(pack => pack.Key == key);
        if (!domain.Editable || found == null || !found.Available) return false;
        if (found.Selected == enabled) return true;
        var scope = child.Length == 0 ? SqueakVoicePackScope.Race : SqueakVoicePackScope.Xenotype;
        var next = Settings.GetVoicePackSelectionStatus(scope, race, child).EnabledKeys.ToList();
        if (enabled) next.Add(key);
        else next.RemoveAll(value => value == key);
        persistence.EditFromWindow(session, () => Settings.SetVoicePackSelection(scope, race, child, next));
        return true;
    }

    public bool TryClose(Guid session, bool retry, out string reason) => persistence.TryCommitForClose(session, retry, out reason);
    public bool TryDiscard(Guid session, out string reason) => persistence.TryDiscardWindow(session, out reason);
    public void Flush() => persistence.Flush(true);
#if US_DEV
    public void SelectDevelopmentCandidate() => ResponseDebugActions.SelectCandidate();
#endif
}
