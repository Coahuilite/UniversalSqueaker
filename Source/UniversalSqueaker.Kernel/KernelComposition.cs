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

// Each admitted product has an independent settings identity and lifetime. The elected
// implementation and the official settings window do not confer control of another product.
internal sealed partial class KernelComposition : A.INativeKernel
{
    internal const string PackageId = "coahuilite.universalsqueaker";
    internal static KernelComposition? Instance { get; private set; }
    internal static IReadOnlyDictionary<string, GameSettings> RuntimeSettings { get; private set; } = null!;
    private static Harmony? harmony;
    private static volatile bool resolvingKnownExposables;
    private KernelComposition() { }

    // Injected by Hosting before Attach. The elected assembly and the settings manager can
    // belong to different packages. Sharing only BCL and native types avoids a dependency cycle.
    private static IReadOnlyDictionary<string, ModContentPack> hosts = null!;
    private static Func<Assembly, string?> ownerOf = null!;
    private static Func<string, bool> authorized = null!;
    private static Action declineManagement = null!;
    private static Action? stop;
    private static readonly SortedDictionary<string, GameSettingsPersistence> locals = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> unavailable = new(StringComparer.Ordinal);
    private static GameSettingsPersistence? Official => locals.GetValueOrDefault(PackageId);
    internal static string? CallerId(Assembly caller) => ownerOf(caller);
    internal static bool IsHost(string id) => hosts.ContainsKey(id);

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

    private static void Unavailable(string id, string reason)
    {
        unavailable[id] = reason;
        if (id == PackageId) declineManagement();
        ReportFailure(id + ":" + reason);
    }

    internal static void DeclineSettings(GameSettingsPersistence writer, Exception error)
    {
        writer.LocalSettings.SuspendRuntime();
        Unavailable(writer.PackageId, "SettingsStartupFailed:" + error.GetType().Name);
    }

    private static void LoadSettings(string id, string folder, string handle)
    {
        try
        {
            var proof = UsConfigFormat.ProveForCommit(GameSettingsPersistence.TargetFileFor(folder, handle));
            if (!UsConfigFormat.AllowsRewrite(proof.State))
            {
                Unavailable(id, UsConfigFormat.Reason(proof.State, proof.Format));
                return;
            }
            var loaded = proof.State == UsConfigFormat.DiskState.NewFile ? new GameSettings()
                : LoadedModManager.ReadModSettings<GameSettings>(folder, handle);
            if (!double.IsFinite(loaded.activity) || loaded.activity <= 0
                || !float.IsFinite(loaded.globalVolumeFactor) || loaded.globalVolumeFactor is < 0 or > 1)
            {
                Unavailable(id, "InvalidSystemProfile");
                return;
            }
            var writer = new GameSettingsPersistence(loaded, folder, handle, () => authorized(id), id);
            writer.InitializeLoadedProof(proof);
            if (writer.WindowWritable) locals.Add(id, writer);
            else Unavailable(id, "ConfigLoadedDocumentNotProven");
        }
        catch (Exception error)
        {
            Unavailable(id, "KernelSettingsLoadFailed:" + error.GetType().Name);
        }
    }

    private static void StartSettings()
    {
        // These are persistent storage identities, not type names or authorization tokens.
        // Keep the roles distinct even if two owners have the same final directory name.
        const string officialHandle = "UniversalSqueakerMod";
        const string localHandle = "UniversalSqueaker";
        var candidates = new List<(string Id, string Folder, string Handle, string Target)>();
        foreach (var (id, host) in hosts)
        {
            if (!authorized(id)) continue;
            string handle = id == PackageId ? officialHandle : localHandle;
            try
            {
                string folder = host.FolderName;
                candidates.Add((id, folder, handle, GameSettingsPersistence.TargetFileFor(folder, handle)));
            }
            catch (Exception error) { Unavailable(id, "SettingsIdentityUnavailable:" + error.GetType().Name); }
        }
        foreach (var group in candidates.GroupBy(c => c.Target, StringComparer.OrdinalIgnoreCase))
        {
            if (group.Count() != 1)
            {
                foreach (var conflict in group) Unavailable(conflict.Id, "HostSettingsIdentityConflict");
                continue;
            }
            var client = group.Single();
            LoadSettings(client.Id, client.Folder, client.Handle);
        }
        RuntimeSettings = locals.ToDictionary(p => p.Key, p => p.Value.LocalSettings, StringComparer.Ordinal);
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
        if (!locals.TryGetValue(id, out var writer) || unavailable.ContainsKey(id))
            return (false, false, false, 0, unavailable.GetValueOrDefault(id, "LocalSettingsUnavailable"));
        var owner = writer.Owner;
        bool ready = writer.WindowWritable && writer.LocalSettings.RuntimeDomain?.Ready == true;
        return (ready, owner.Dirty, owner.PublicationPending, owner.PhysicalSaveCount,
            ready ? owner.Failure : "SettingsDomainUnavailable");
    }

    // Exactly one entry verified by the trusted preflight. K cannot infer configuration identity
    // from its own assembly location.
    internal static A.INativeKernel Attach(Assembly contracts, Action<int, string> emit)
    {
        if (Instance != null) throw new InvalidOperationException("US Kernel already attached");
        if (!ReferenceEquals(contracts, typeof(A.INativeKernel).Assembly))
            throw new InvalidOperationException("US binding identity mismatch");
        A.DiscoveryRuntime.LogEmit = emit;
        KernelComposition instance;
        try
        {
            harmony = new Harmony(PackageId + ".kernel");
            InstallKnownExposableResolution(harmony);
            StartSettings();
            instance = new KernelComposition();
            Instance = instance;
            A.DiscoveryRuntime.Kernel = instance;
            GameBootstrap.Start(harmony, locals);
        }
        catch { Fail("KernelAttachFailed"); throw; }
        if (A.DiscoveryRuntime.Kernel == null) throw new InvalidOperationException(A.DiscoveryRuntime.Failure);
        return instance;
    }

    // The native deep reader resolves even an omitted Class through GenTypes, whose active
    // assembly list does not include the authenticated, non-scanned Kernel. Keep this resolution
    // available while reading nested settings records.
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

    internal static bool ProvidesManagement => Official?.WindowWritable == true;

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

    public void Spawn(ThingComp comp) => PawnCompRuntime.For((NativeCompSqueaker)comp).PostSpawnSetup(false);
    public void Destroy(ThingComp comp, Map map) => PawnCompRuntime.For((NativeCompSqueaker)comp).PostDestroy(DestroyMode.Vanish, map);
    public void Tick(ThingComp comp) => PawnCompRuntime.For((NativeCompSqueaker)comp).CompTick();
    public bool Declare(A.Authoring.NotificationContract contract) => SqueakerRuntime.DeclareNotification(ContractAdapter.Notification(contract));
    public bool Notify(Assembly caller, Thing subject, string action)
        => CallerId(caller) is { } id && SqueakerRuntime.NotifyObject(id, new NativeSubject(subject), action);
    public bool Notify(Assembly caller, RimWorld.Planet.WorldObject subject, string action)
        => CallerId(caller) is { } id && SqueakerRuntime.NotifyObject(id, new NativeSubject(subject), action);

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
        if (id == null || !A.DiscoveryRuntime.Admits(caller))
        {
            diagnostic = "IncompatibleClient";
            return A.BehaviorOverrideResult.Rejected;
        }
        // An admitted definition or notification provider has no settings writer of its own.
        // In particular it must never fall through to the official player's document.
        if (!hosts.ContainsKey(id) || !locals.TryGetValue(id, out var writer) || !writer.WindowWritable)
        {
            diagnostic = "SettingsAuthorityUnavailable";
            return A.BehaviorOverrideResult.Rejected;
        }
        if (writer.LocalSettings.RuntimeDomain is not { } domain || !domain.OwnsAction(action)
            || !domain.OwnsTarget(family, targetNamespace, target, child))
        {
            diagnostic = "OutsideHostScope";
            return A.BehaviorOverrideResult.Rejected;
        }
        var adapted = ContractAdapter.Values(values);
        if (commit)
            return writer.TryCommitBehaviorOverride(family, targetNamespace, target, child, action, adapted, out diagnostic)
                ? A.BehaviorOverrideResult.Committed : A.BehaviorOverrideResult.Rejected;
        return writer.TryQueueBehaviorOverride(family, targetNamespace, target, child, action, adapted, out diagnostic)
            ? A.BehaviorOverrideResult.Queued : A.BehaviorOverrideResult.Rejected;
    }

    public bool MainMenuEntry => Official?.LocalSettings.showMainMenuEntry == true;
    public bool OptionsEntry => Official?.LocalSettings.showOptionsEntry == true;
    public A.OutputStatus EntryStatus => Official?.LocalSettings is { } settings
        ? A.OutputStatus.From(settings.enabled, settings.globalVolumeFactor) : A.OutputStatus.From(false, 0);
    public bool SuggestPackAssignment => Official is { WindowWritable: true } writer &&
        SqueakAudioPoolNotificationService.SuggestAssignment(writer.LocalSettings, SqueakXenotypeCatalog.Current);
    public A.IUsRuntimeSettings OpenSettings(Guid session) => Official is { WindowWritable: true } writer
        ? new SettingsSession(session, writer.LocalSettings, writer) : throw new InvalidOperationException("ManagementUnavailable");
    public void Flush() => Official?.Flush(true);
#if US_DEV
    public void SelectDevelopmentCandidate() => ResponseDebugActions.SelectCandidate();
#endif
}
