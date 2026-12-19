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

// Hosting proves which package can manage settings. The Kernel alone selects the file for
// that role, independent of which package supplied the implementation.
internal sealed partial class KernelComposition : A.INativeKernel
{
    internal const string PackageId = "coahuilite.universalsqueaker";
    internal static KernelComposition? Instance { get; private set; }
    internal static GameSettings Settings { get; private set; } = null!;
    private readonly GameSettingsPersistence persistence;
    private static Harmony? harmony;
    private static volatile bool resolvingKnownExposables;
    private KernelComposition(GameSettingsPersistence persistence) { this.persistence = persistence; }

    // Injected by Hosting before Attach. The elected assembly and the settings manager can
    // belong to different packages. Sharing only BCL and native types avoids a dependency cycle.
    private static IReadOnlyDictionary<string, ModContentPack> hosts = null!;
    private static Func<Assembly, string?> ownerOf = null!;
    private static Func<string, bool> authorized = null!;
    private static Action declineManagement = null!;
    private static Action? stop;
    private static readonly SortedDictionary<string, GameSettingsPersistence> locals = new(StringComparer.Ordinal);
    private static bool managed;

    internal static void ConfigureHosts(IReadOnlyDictionary<string, ModContentPack> clients, Func<Assembly, string?> owner,
        Func<string, bool> canWrite, Action decline, Action revoke)
    {
        if (stop != null) throw new InvalidOperationException("HostAuthorityAlreadyInstalled");
        hosts = clients;
        ownerOf = owner;
        authorized = canWrite;
        declineManagement = decline;
        stop = revoke;
    }

    private static GameSettingsPersistence? LoadSettings(string id, string folder, string handle)
    {
        try
        {
            var proof = UsConfigFormat.ProveForCommit(GameSettingsPersistence.TargetFileFor(folder, handle));
            if (!UsConfigFormat.AllowsRewrite(proof.State))
            {
                ReportFailure(id + ":" + UsConfigFormat.Reason(proof.State, proof.Format));
                return null;
            }
            var loaded = proof.State == UsConfigFormat.DiskState.NewFile ? new GameSettings()
                : LoadedModManager.ReadModSettings<GameSettings>(folder, handle);
            var writer = new GameSettingsPersistence(loaded, folder, handle, () => authorized(id));
            writer.InitializeLoadedProof(proof);
            if (writer.WindowWritable) return writer;
            ReportFailure(id + ":ConfigLoadedDocumentNotProven");
        }
        catch (Exception error)
        {
            ReportFailure(id + ":KernelSettingsLoadFailed:" + error.GetType().Name);
        }
        return null;
    }

    private static GameSettingsPersistence StartSettings()
    {
        // These are persistent storage identities, not type names or authorization tokens.
        // Keep the roles distinct even if two owners have the same final directory name.
        const string officialHandle = "UniversalSqueakerMod";
        const string localHandle = "UniversalSqueaker";
        if (authorized(PackageId) && LoadSettings(PackageId, hosts[PackageId].FolderName, officialHandle) is { } official)
        {
            managed = true;
            return official;
        }
        // An unavailable manager is never a reason to overwrite its file. A healthy management
        // installation returns above and never even opens a host’s private US settings.
        declineManagement();
        var candidates = hosts.Where(h => authorized(h.Key)).ToArray();
        var groups = candidates.GroupBy(h =>
            GameSettingsPersistence.TargetFileFor(h.Value.FolderName, localHandle), StringComparer.OrdinalIgnoreCase);
        foreach (var group in groups)
        {
            if (group.Count() != 1) { ReportFailure("HostSettingsIdentityConflict"); continue; }
            var client = group.Single();
            var local = LoadSettings(client.Key, client.Value.FolderName, localHandle);
            if (local != null) locals.Add(client.Key, local);
        }
        // The runtime consumes one composite snapshot. It has no physical identity or writer.
        var composite = new GameSettings();
        // Process-wide diagnostics require unanimous opt-in. An explicit opt-out always wins.
        if (locals.Values.Any(x => x.LocalSettings.devLoggingMode == SqueakDevLoggingMode.Disabled))
            composite.devLoggingMode = SqueakDevLoggingMode.Disabled;
        else if (locals.Count == candidates.Length && locals.Count != 0
            && locals.Values.All(x => x.LocalSettings.devLoggingMode == SqueakDevLoggingMode.Enabled))
            composite.devLoggingMode = SqueakDevLoggingMode.Enabled;
        return new GameSettingsPersistence(composite, locals.Values.ToArray());
    }

    internal static string? LocalPackageFor(Assembly caller)
    {
        string? id = ownerOf(caller);
        return A.DiscoveryRuntime.Ready && GameRuntime.IsOwnerThread && id != null
            && locals.TryGetValue(id, out var local) && local.WindowWritable ? id : null;
    }

    internal static GameSettingsPersistence? LocalSettingsFor(Assembly caller)
        => LocalPackageFor(caller) is { } id ? locals[id] : null;

    internal static (bool, bool, bool, long, string) ReadSettings(string id)
    {
        var writer = managed && id == PackageId ? Instance?.persistence : locals.GetValueOrDefault(id);
        if (writer == null) return (false, false, false, 0, managed ? "ManagedByOfficial" : "LocalSettingsUnavailable");
        var owner = writer.Owner;
        return (writer.WindowWritable, owner.Dirty, owner.PublicationPending, owner.PhysicalSaveCount, owner.Failure);
    }

    internal static void MergeHostSettings()
    {
        if (managed) return;
        // Stage the union away from the live settings so a failed merge cannot expose half a set.
        var combined = new GameSettings();
        var output = new Dictionary<Kernel.AudioDomain, VoicePackSelectionRecord>();
        foreach (var pair in locals)
        {
            if (!pair.Value.WindowWritable) continue;
            var local = pair.Value.LocalSettings;
            HostPackSelection.Merge(combined, output, pair.Key, local);
            foreach (var row in local.actionTuning)
                if (row != null && row.IsValidLayer(out _) && OwnsTarget(pair.Key, row.serviceFamily, row.targetNamespace,
                    row.serviceFamily == "Pawn" ? row.raceDefName : row.objectTarget))
                    combined.actionTuning.Add(ActionTuningRecord.Clone(row));
        }
        Settings.actionTuning = combined.actionTuning;
        Settings.voicePackSelections = combined.voicePackSelections;
    }

    private static bool OwnsTarget(string id, string family, string targetNamespace, string target)
    {
        if (string.IsNullOrWhiteSpace(target)) return false;
        if (family == "NonPawn") return targetNamespace == id;
        Def? definition = family switch
        {
            "Pawn" or "Thing" => DefDatabase<ThingDef>.GetNamedSilentFail(target),
            "WorldObject" => DefDatabase<WorldObjectDef>.GetNamedSilentFail(target),
            _ => null
        };
        return definition != null && ReferenceEquals(definition.modContentPack, hosts[id]);
    }

    // Exactly one entry verified by the trusted preflight. K cannot infer configuration identity
    // from its own assembly location.
    internal static A.INativeKernel Attach(Assembly core, Assembly contracts, Action<int, string> emit)
    {
        if (Instance != null) throw new InvalidOperationException("US Kernel already attached");
        if (!ReferenceEquals(core, typeof(CoreActions).Assembly)
            || !ReferenceEquals(contracts, typeof(A.INativeKernel).Assembly))
            throw new InvalidOperationException("US binding identity mismatch");
        A.DiscoveryRuntime.LogEmit = emit;
        KernelComposition instance;
        try
        {
            harmony = new Harmony(PackageId + ".kernel");
            InstallKnownExposableResolution(harmony);
            instance = new KernelComposition(StartSettings());
            Settings = instance.persistence.LocalSettings;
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

    internal static bool ProvidesManagement => managed && authorized(PackageId);

    internal static void ReadyToServe() { A.DiscoveryRuntime.Failure = ""; A.DiscoveryRuntime.Ready = true; }
    internal static void Fail(string reason)
    {
        stop?.Invoke();
        A.DiscoveryRuntime.AcceptsPackage = null;
        A.DiscoveryRuntime.AcceptsCaller = null;
        resolvingKnownExposables = false;
        A.DiscoveryRuntime.Ready = false;
        A.DiscoveryRuntime.Kernel = null;
        A.DiscoveryRuntime.Failure = reason;
        try { harmony?.UnpatchAll(PackageId + ".kernel"); }
        catch (Exception error) { ReportFailure("KernelUnpatchFailed:" + error.GetType().Name); }
        ReportFailure(reason);
        A.DiscoveryRuntime.LogEmit = null;
        Instance = null;
    }
    private static void ReportFailure(string reason)
    {
        try { A.DiscoveryRuntime.LogEmit?.Invoke(2, "usdiag US Kernel: " + reason); }
        catch (Exception) { /* A failed diagnostic must not re-enter startup. */ }
    }
    internal void QueueSettingsSave() => persistence.Queue();
    internal void PublishQueuedSettings() => persistence.PublishQueuedSettings();

    public void Spawn(ThingComp comp) => PawnCompRuntime.For((NativeCompSqueaker)comp).PostSpawnSetup(false);
    public void Destroy(ThingComp comp, Map map) => PawnCompRuntime.For((NativeCompSqueaker)comp).PostDestroy(DestroyMode.Vanish, map);
    public void Tick(ThingComp comp) => PawnCompRuntime.For((NativeCompSqueaker)comp).CompTick();
    public bool Declare(A.Authoring.NotificationContract contract) => SqueakerRuntime.DeclareNotification(ContractAdapter.Notification(contract));
    public bool Notify(Thing subject, string action) => SqueakerRuntime.NotifyObject(new NativeSubject(subject), action);
    public bool Notify(RimWorld.Planet.WorldObject subject, string action) => SqueakerRuntime.NotifyObject(new NativeSubject(subject), action);

    public A.BehaviorOverrideResult QueueOverride(Assembly caller, string family, string targetNamespace, string target, string child,
        string action, A.BehaviorValues values, out string diagnostic)
        => Override(false, caller, family, targetNamespace, target, child, action, values, out diagnostic);

    public A.BehaviorOverrideResult CommitOverride(Assembly caller, string family, string targetNamespace, string target, string child,
        string action, A.BehaviorValues values, out string diagnostic)
        => Override(true, caller, family, targetNamespace, target, child, action, values, out diagnostic);

    private A.BehaviorOverrideResult Override(bool commit, Assembly caller, string family, string targetNamespace, string target,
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
        var id = ownerOf(caller);
        var writer = persistence;
        if (id == null || !A.DiscoveryRuntime.Admits(caller))
        {
            diagnostic = "IncompatibleClient";
            return A.BehaviorOverrideResult.Rejected;
        }
        // An admitted definition or notification provider has no settings writer of its own.
        // In particular it must never fall through to the official player's document.
        if (!hosts.ContainsKey(id))
        {
            diagnostic = "SettingsAuthorityUnavailable";
            return A.BehaviorOverrideResult.Rejected;
        }
        if (id != PackageId)
        {
            if (managed || !locals.TryGetValue(id, out writer) || !OwnsTarget(id, family, targetNamespace, target))
            {
                diagnostic = managed ? "ManagedByOfficial" : "OutsideHostScope";
                return A.BehaviorOverrideResult.Rejected;
            }
        }
        if (!writer.WindowWritable)
        {
            diagnostic = "SettingsAuthorityUnavailable";
            return A.BehaviorOverrideResult.Rejected;
        }
        var adapted = ContractAdapter.Values(values);
        if (commit)
            return writer.TryCommitBehaviorOverride(family, targetNamespace, target, child, action, adapted, out diagnostic)
                ? A.BehaviorOverrideResult.Committed : A.BehaviorOverrideResult.Rejected;
        return writer.TryQueueBehaviorOverride(family, targetNamespace, target, child, action, adapted, out diagnostic)
            ? A.BehaviorOverrideResult.Queued : A.BehaviorOverrideResult.Rejected;
    }

    public bool MainMenuEntry => Settings.showMainMenuEntry;
    public bool OptionsEntry => Settings.showOptionsEntry;
    public A.OutputStatus EntryStatus => A.OutputStatus.From((A.SettingsMode)Settings.voicePackMode, Settings.globalVolumeFactor);
    public bool SuggestPackAssignment => persistence.WindowWritable &&
        SqueakAudioPoolNotificationService.SuggestAssignment(Settings, SqueakXenotypeCatalog.Current);
    public A.IUsRuntimeSettings OpenSettings(Guid session) => new SettingsSession(session, Settings, persistence);
    public void Flush() => persistence.Flush(true);
#if US_DEV
    public void SelectDevelopmentCandidate() => ResponseDebugActions.SelectCandidate();
#endif
}
