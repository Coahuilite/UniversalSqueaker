extern alias author;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UniversalSqueaker.Sdk;
using Verse;
using Hosting = author::UniversalSqueaker.Hosting;

namespace UniversalSqueaker;

// The bootstrap calls this once, directly on the authenticated assembly.
internal static class FrameworkEntry
{
    internal static Hosting.IFrameworkService Bind(Hosting.IBootstrapContext context) => KernelComposition.Bind(context);
}

internal sealed partial class KernelComposition : Hosting.IFrameworkService
{
    // Names the shared XML domain. It conveys neither election priority nor authority over another product.
    internal const string PackageId = "coahuilite.universalsqueaker";
    private const string HookId = "UniversalSqueaker.Framework";
    private static Hosting.IBootstrapContext authority = null!;
    private static readonly Dictionary<string, string> delegated = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Action<string>> readers = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> failures = new(StringComparer.Ordinal);
    private static bool sealedRoutes;
    private enum Phase { Starting, Published, Reloading, Stopped }
    private static volatile Phase phase;
    internal static bool Published => phase == Phase.Published;
    private static Harmony? harmony;
    private static Func<bool>? restorePackages;

    private KernelComposition() { }

    internal static KernelComposition Bind(Hosting.IBootstrapContext context)
    {
        if (authority != null) throw new InvalidOperationException("FrameworkAlreadyBound");
        authority = context;
        try
        {
            harmony = new Harmony(HookId);
            GameBootstrap.Start(harmony);
            return new KernelComposition();
        }
        catch
        {
            Fail("FrameworkAttachFailed");
            throw;
        }
    }

    // The loader supplies installation facts. All live entry points use the same
    // Framework policy, including delegates captured before a native reload.
    internal static string? ActiveCaller(Assembly caller) =>
        (phase is Phase.Starting or Phase.Published) && authority.Admits(caller) ? authority.OwnerOf(caller) : null;
    internal static bool AdmitsContent(string id) => authority.AdmitsContent(id);
    internal static bool IsHost(string id) => authority.Hosts.ContainsKey(id);
    internal static IEnumerable<string> Hosts => authority.Hosts.Keys;
    private static bool Authorized(Assembly caller, string id) => ActiveCaller(caller) == id;
    private static bool Owner(Assembly caller, string id) => Authorized(caller, id) && !delegated.ContainsKey(id);
    public bool ReadyFor(string packageId) => Published && authority.Active(packageId)
        && SqueakerRuntime.DomainFor(packageId)?.Ready == true;
    public string FailureFor(string packageId)
    {
        if (ReadyFor(packageId)) return "";
        string recipient = delegated.GetValueOrDefault(packageId) ?? packageId;
        return failures.GetValueOrDefault(recipient) ?? (Published ? "ConfigurationUnavailable" : "FrameworkNotReady");
    }

    public Delegate? Resolve(Assembly caller, string id, int major)
    {
        // Bootstrap is never an admitted host. Only the elected loader may
        // register this callback, and only during the original bind.
        if (id == "us.bootstrap.reload" && major == 1 && !sealedRoutes && caller == typeof(Hosting.UsHost).Assembly)
            return new Action<Func<bool>>(restore => restorePackages ??= restore);
        if (major != 1 || ActiveCaller(caller) is not { } product) return null;
        // The actual assembly and package are captured here. No operation takes an asserted source.
        bool Owns() => Owner(caller, product);
        RuntimeDomain? Domain() => Owns() && GameRuntime.IsOwnerThread ? SqueakerRuntime.DomainFor(product) : null;
        string Apply(string body, bool publish)
        {
            if (Domain() is not { } domain) return "ConfigurationUnavailable";
            var failure = domain.Submit(body, publish);
            if (publish && failure == "") failures.Remove(product);
            else if (publish && !domain.Ready) failures[product] = failure;
            return failure;
        }
        return id switch
        {
            // A carrier may query its own authored default even after delegation.
            // Product edits remain limited to the receiving domain's writer.
            "us.audio.packVolume" => new Func<string, double?>(defName =>
                GameRuntime.IsOwnerThread && Authorized(caller, product)
                && SqueakerRuntime.DomainFor(product) is { } current
                ? current.Inputs.Packs.FirstOrDefault(p => p.SelectionKey == product + ":" + defName)?.DefaultVolume
                : null),
            "us.configuration.owner" => (Func<bool>)Owns,
            "us.configuration.delegate" => new Func<string, bool>(target =>
                Owns() && !sealedRoutes && !readers.ContainsKey(product) && target != product
                && !string.IsNullOrEmpty(target) && IsHost(target) && !delegated.ContainsKey(target)
                && !delegated.ContainsValue(product) && delegated.TryAdd(product, target)),
            "us.configuration.catalog" => new Action<Action<string>>(receive =>
            {
                // Pending delegates may register their own reader. A completed transfer never
                // invokes it. If the designated mod fails to attach, isolation is restored
                // before any product is allowed to read or publish its settings.
                if (!Authorized(caller, product) || receive == null || sealedRoutes && !Owns())
                    throw new InvalidOperationException("ConfigurationNotAuthorized");
                if (Published && Domain() is { } domain) receive(domain.Describe());
                else if (sealedRoutes || !readers.TryAdd(product, receive))
                    throw new InvalidOperationException("CatalogRegistrationClosed");
            }),
            "us.configuration.validate" => new Func<string, string>(body => Apply(body, false)),
            "us.configuration.publish" => new Func<string, string>(body => Apply(body, true)),
            "us.configuration.sources" => new Func<string, string>(body =>
                (Domain() ?? throw new InvalidOperationException("ConfigurationUnavailable")).PrepareSources(body)),
            "us.configuration.explain" => new Func<string, string>(target => Domain()?.Explain(target) ?? "[]"),
            "us.configuration.preset" => new Func<PresetActionValues, string>(item => Domain()?.Preset(item) ?? ""),
            "us.configuration.contributes" => new Func<Def, bool>(def => Domain() is { } recipient
                && ContributionAccess.Allows(def) && SqueakerRuntime.Contributes(def, recipient)),
            "us.diagnostics.history" => new Func<string, string>(query => Domain() is { Ready: true } domain
                ? SqueakerRuntime.ObservedInstances(domain, query) : ""),
            _ => null
        };
    }

    internal static IEnumerable<(string Source, string Recipient)> FreezeRoutes()
    {
        sealedRoutes = true;
        foreach (var id in Hosts.OrderBy(x => x, StringComparer.Ordinal))
        {
            if (!authority.Active(id))
            {
                Report(1, $"product={id} reason=HostNotAttached");
                continue;
            }
            string recipient = delegated.GetValueOrDefault(id) ?? id;
            if (!authority.Active(recipient))
            {
                delegated.Remove(id);
                Report(1, $"product={id} delegation={recipient} reason=RecipientNotAttached");
                recipient = id;
            }
            yield return (id, recipient);
        }
    }

    internal static void SupplyCatalogs()
    {
        if (phase != Phase.Starting) return;
        // All actual declarations and native bindings have been collected. Products may now
        // submit their first snapshot before IsReady, independently of every other product.
        foreach (var domain in SqueakerRuntime.Domains)
        {
            if (!readers.TryGetValue(domain.Id, out var receive) || !authority.Active(domain.Id)) continue;
            try { receive(domain.Describe()); }
            catch (Exception error) when (SqueakLog.IsOrdinary(error))
            {
                failures[domain.Id] = "ConfigurationCallbackFailed:" + error.GetType().Name;
                Report(1, domain.Id + ":" + failures[domain.Id]);
            }
        }
        readers.Clear();
        DiscoveryRuntime.Failure = "";
        UnityStubs.ModLoadingHooks.AfterAssembliesLoaded += OnAssembliesLoaded;
        SetPhase(Phase.Published);
    }

    private static void SetPhase(Phase next)
    {
        // The protocol-1 shells only need the dispatch switch. Domain readiness
        // belongs here and can differ across products on the same service.
        phase = next;
        DiscoveryRuntime.Ready = Published;
        if (!Published) return;
        foreach (var domain in SqueakerRuntime.Domains)
            Report(domain.Ready ? 0 : 1, $"domain={domain.Id} members={string.Join(",", SqueakerRuntime.Members(domain))} ready={domain.Ready}");
    }

    // This native callback also runs for in-place XML reloads. Only a fresh
    // package list invalidates the old authority. Wait for native audio and
    // translations on the main thread before making the service ready again.
    private static void OnAssembliesLoaded(IReadOnlyList<Assembly> _)
    {
        if (!Published || authority.Hosts.Values.All(LoadedModManager.RunningModsListForReading.Contains)) return;
        // No writer, including a previously resolved delegate, can use the
        // refreshed package references while native resources are incomplete.
        SetPhase(Phase.Reloading);
        UsAudioBindings.InitializeAfterNativeAudioResolution(() =>
        {
            if (phase != Phase.Reloading) return;
            try
            {
                if (!GameRuntime.IsOwnerThread || !PlayDataLoader.Loaded || Current.Game != null ||
                    Current.ProgramState != ProgramState.Entry || restorePackages?.Invoke() != true)
                {
                    Fail("HostInactive:ReloadRequiresRestart");
                    return;
                }
                GameBootstrap.RefreshNativeDefinitions();
                SetPhase(Phase.Published);
                Report(0, "nativeDefinitions=Reloaded");
            }
            catch (Exception error) when (SqueakLog.IsOrdinary(error))
            {
                Fail("HostInactive:ReloadFailed:" + error.GetType().Name);
            }
        });
    }

    internal static void Fail(string reason)
    {
        SetPhase(Phase.Stopped);
        UnityStubs.ModLoadingHooks.AfterAssembliesLoaded -= OnAssembliesLoaded;
        readers.Clear();
        try { harmony?.UnpatchAll(HookId); }
        catch (Exception error) { Report(2, "UnpatchFailed:" + error.GetType().Name); }
        authority.Fail(reason);
    }

    private static void Report(int level, string text) => Emit(level, "usdiag US Framework: " + text);

    internal static void Emit(int level, string text)
    {
        try { authority.Emit(level, text); }
        catch (Exception error) when (SqueakLog.IsOrdinary(error)) { }
    }

    public void Spawn(ThingComp comp) => PawnCompRuntime.For((NativeCompSqueaker)comp).PostSpawnSetup(false);
    public void Destroy(ThingComp comp, Map map) => PawnCompRuntime.For((NativeCompSqueaker)comp).PostDestroy(DestroyMode.Vanish, map);
    public void Tick(ThingComp comp) => PawnCompRuntime.For((NativeCompSqueaker)comp).CompTick();
}
