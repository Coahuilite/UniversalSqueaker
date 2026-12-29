using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using RimWorld;
using Verse;

namespace UniversalSqueaker.Hosting;

internal static class SqueakLogSink
{
    internal static void Emit(int level, string text)
    {
        try
        {
            if (level == 1) Log.Warning(text);
            else if (level == 2) Log.Error(text);
            else Log.Message(text);
        }
        catch (Exception) { /* Native diagnostics never control admission. */ }
    }
}

internal static class UsLocatorEntry
{
    // Shared with the old loader. Never clear on error, teardown or re-entry.
    private const string SlotKey = "UniversalSqueaker.Hosting.ProcessOwner";
    private static BootstrapContext? current;
    private static string failure = "AttachInProgress";
    private static bool attaching;
    private static readonly Dictionary<string, string> earlierRejections = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> warnings = new(StringComparer.Ordinal);

    internal static UsHostBinding Attach(ModContentPack content, Assembly caller)
    {
        string id = BootstrapContext.Id(content);
        lock (string.Intern(SlotKey))
        {
            if (attaching) return new UsHostBinding(id, caller, "AttachInProgress");
            attaching = true;
            try { return AttachLocked(content, caller, id); }
            catch (Exception error)
            {
                // A bad discovery input from one caller must not abort Verse's Mod creation.
                string reason = "HostDiscoveryFailed:" + error.GetType().Name;
                Report(1, $"rejected={id} reason={reason}");
                Warn(id, reason);
                return new UsHostBinding(id, caller, reason);
            }
            finally { attaching = false; }
        }
    }

    private static UsHostBinding AttachLocked(ModContentPack content, Assembly caller, string id)
    {
        var mods = LoadedModManager.RunningModsListForReading;
        if (id.Length == 0 || !mods.Contains(content) || !content.assemblies.loadedAssemblies.Contains(caller) ||
            caller == typeof(UsHost).Assembly || !BootstrapContext.HasHostEntry(caller) ||
            mods.Any(m => !ReferenceEquals(m, content) && (BootstrapContext.Id(m) == id ||
                m.assemblies.loadedAssemblies.Contains(caller))))
        {
            Report(1, $"rejected={id} reason=HostNotDiscovered");
            return new UsHostBinding(id, caller, "HostNotDiscovered");
        }
        var domain = AppDomain.CurrentDomain;
        var owner = domain.GetData(SlotKey);
        if (owner == null)
        {
            if (earlierRejections.TryGetValue(id, out var rejected)) return new UsHostBinding(id, caller, rejected);
            var first = FrameworkManifest.Read(content, id);
            if (first.Demand == null)
            {
                string reason = first.DemandFailure.Length == 0 ? "MissingRequirement" : first.DemandFailure;
                earlierRejections.Add(id, reason);
                Report(1, $"rejected={id} reason={reason}");
                Warn(id, reason);
                return new UsHostBinding(id, caller, reason);
            }
            domain.SetData(SlotKey, typeof(UsHost).Assembly);
            try
            {
                current = new BootstrapContext(mods.ToArray());
                Report(0, $"trigger={id} caller={caller.GetName().Name} bootstrap={typeof(UsHost).Assembly.FullName} " +
                    $"bootstrapCarrier={current.BootstrapCarrier} bootstrapSha256={current.BootstrapDigest}");
                Start(current, content, caller, first);
            }
            catch (Exception error)
            {
                var cause = error.InnerException ?? error;
                failure = "FrameworkBindingFailed:" + cause.GetType().Name;
                Report(1, failure);
                current?.Fail(failure);
            }
        }
        else if (!ReferenceEquals(owner, typeof(UsHost).Assembly))
        {
            Report(1, $"rejected={id} reason=ProcessOwnerConflict");
            Warn(id, "ProcessOwnerConflict");
            return new UsHostBinding(id, caller, "ProcessOwnerConflict");
        }

        if (current?.Service == null || current.Failure != null)
        {
            string reason = current?.Failure ?? failure;
            // Fail already queued the compatible hosts together, even if the
            // native event queue ran the notice synchronously.
            if (reason != "AttachInProgress" && current?.Hosts.ContainsKey(id) != true) Warn(id, reason);
            return new UsHostBinding(id, caller, reason, current);
        }
        return new UsHostBinding(id, caller, current.Register(content, caller), current);
    }

    private static void Start(BootstrapContext context, ModContentPack content, Assembly caller, FrameworkManifest first)
    {
        string? conflict = Conflict();
        if (conflict != null) { context.Fail(conflict); return; }
        var winner = context.Elect(content, first, earlierRejections);
        if (winner == null) { context.Fail("NoValidCandidate"); return; }
        if (context.Hosts.Count == 0) { context.Fail("NoCompatibleHost"); return; }

        // The first caller can lose its own election. Start for the compatible packages anyway.
        context.Register(content, caller);
        using var stream = new MemoryStream(winner.Bytes, false);
        var assembly = AssemblyLoadContext.Default.LoadFromStream(stream);
        var entry = assembly.GetType("UniversalSqueaker.FrameworkEntry", true)!;
        var bind = entry.GetMethod("Bind", BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly,
            null, new[] { typeof(IBootstrapContext) }, null);
        if (entry.Assembly != assembly || bind == null || !bind.IsAssembly || bind.IsGenericMethod ||
            bind.ReturnType != typeof(IFrameworkService) || bind.GetParameters()[0].ParameterType != typeof(IBootstrapContext))
        {
            context.Fail("BindSignatureMismatch");
            return;
        }

        DiscoveryRuntime.AcceptsPackage = context.AdmitsContent;
        DiscoveryRuntime.AcceptsCaller = context.Admits;
        DiscoveryRuntime.LogEmit = context.Emit;
        var service = bind.CreateDelegate<Func<IBootstrapContext, IFrameworkService>>()(context);
        if (context.Failure != null) return;
        if (service == null || service.GetType().Assembly != assembly)
        {
            context.Fail("FrameworkServiceIdentityMismatch");
            return;
        }
        DiscoveryRuntime.Kernel = service;
        context.Service = service;
        // Optional private handshake. Earlier protocol-1 services return null and
        // therefore cannot reacquire write authority over rebuilt native objects.
        var bootstrap = typeof(UsHost).Assembly;
        if (service.Resolve(bootstrap, "us.bootstrap.reload", 1) is Action<Func<bool>> register)
            register(() => ReferenceEquals(AppDomain.CurrentDomain.GetData(SlotKey), bootstrap) &&
                Conflict(assembly) == null && context.RestoreRunningPackages());
        Report(0, $"bound={context.Version} carrier={context.Carrier}");
    }

    private static string? Conflict(Assembly? bound = null)
    {
        var bootstrap = typeof(UsHost).Assembly;
        var loaded = AppDomain.CurrentDomain.GetAssemblies();
        var mods = LoadedModManager.RunningModsListForReading;
        if (AssemblyLoadContext.GetLoadContext(bootstrap) != AssemblyLoadContext.Default ||
            loaded.Count(a => a.GetName().Name == FrameworkManifest.BootstrapName) != 1 ||
            !mods.Any(m => m.assemblies.loadedAssemblies.Contains(bootstrap)))
            return "BootstrapIdentityConflict";

        foreach (var assembly in loaded)
        {
            var name = assembly.GetName().Name;
            if (name == FrameworkManifest.FrameworkName && !ReferenceEquals(assembly, bound)) return "FrameworkAlreadyLoaded";
            if (Legacy(name) || name == "UniversalSqueaker" && !BootstrapContext.ReferencesBootstrap(assembly))
                return "LegacyLoaderConflict:" + name;
        }

        // A generation shares its ABI across product releases.
        foreach (var mod in mods)
        {
            if (mod.foldersToLoadDescendingOrder.Any(folder =>
                    File.Exists(Path.Combine(folder, "UsKernel", "UsKernelManifest.xml")) ||
                    File.Exists(Path.Combine(folder, "UsKernel", "UniversalSqueaker.Kernel.dll"))))
                return "LegacyCarrierConflict:" + BootstrapContext.Id(mod);
            foreach (var item in ModContentPack.GetAllFilesForModPreserveOrder(mod, "Assemblies/",
                         ext => ext.Equals(".dll", StringComparison.OrdinalIgnoreCase)))
            {
                var file = item.Item2;
                var name = Path.GetFileNameWithoutExtension(file.Name);
                if (Legacy(name) || name == FrameworkManifest.FrameworkName)
                    return "DiscoveryConflict:" + BootstrapContext.Id(mod);
                if (name.Equals(FrameworkManifest.BootstrapName, StringComparison.OrdinalIgnoreCase))
                {
                    if (FrameworkManifest.BootstrapConflict(file.FullName) is { } conflict)
                        return conflict + ":" + BootstrapContext.Id(mod);
                    Report(0, $"bootstrapCopy={BootstrapContext.Id(mod)} " +
                        $"loadedFromHere={string.Equals(file.FullName, bootstrap.Location, StringComparison.OrdinalIgnoreCase)}");
                }
            }
        }
        return null;
    }

    private static bool Legacy(string? name) => name is "UniversalSqueaker.Hosting" or "UniversalSqueaker.Authoring"
        or "UniversalSqueaker.Kernel" or "UniversalSqueaker.Core" or "UniversalSqueaker.RimWorld"
        or "UniversalSqueaker.Standalone";

    internal static void Report(int level, string text) => SqueakLogSink.Emit(level, "usdiag US Bootstrap: " + text);

    internal static void Warn(string id, string reason) => Warn(new[] { id }, reason);

    internal static void Warn(IEnumerable<string> ids, string reason)
    {
        lock (warnings)
        {
            bool queued = warnings.Count != 0;
            foreach (string id in ids) warnings.TryAdd(id, reason);
            if (queued || warnings.Count == 0) return;
        }
        QueueNotice(() => QueueNotice(ShowWarnings));
    }

    private static void QueueNotice(Action show)
    {
        try { LongEventHandler.ExecuteWhenFinished(show); }
        catch (Exception error)
        {
            lock (warnings) warnings.Clear();
            Report(1, "NoticeUnavailable:" + error.GetType().Name);
        }
    }

    private static void ShowWarnings()
    {
        try
        {
            KeyValuePair<string, string>[] pending;
            lock (warnings)
            {
                // A later service stop needs its own notice after partial startup.
                pending = warnings.ToArray();
                warnings.Clear();
            }
            // Message.Draw measures one line. Keep the result and recovery ahead of the
            // package list, group identical reasons and retain every package in the log.
            bool zh = LanguageDatabase.activeLanguage?.folderName == "ChineseSimplified";
            string status = current switch
            {
                { Service: null } or null => zh ? "US 未启动。" : "US did not start.",
                { Failure: not null } => zh ? "US 已停止。" : "US stopped.",
                _ => zh ? $"兼容模组可接入 US {current.Version}。" : $"US {current.Version} loaded for compatible mods."
            };
            string action = zh ? "请更新下列模组并重启" : "Update and restart";
            var affected = pending.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .GroupBy(kv => Describe(kv.Value, zh))
                .Select(g => $"{string.Join(", ", g.Select(kv => kv.Key))} ({g.Key})");
            Messages.Message($"{status} {action}: {string.Join(", ", affected)}",
                MessageTypeDefOf.SilentInput, false);
        }
        catch (Exception error) { Report(1, "NoticeUnavailable:" + error.GetType().Name); }
    }

    private static string Describe(string reason, bool zh) => reason switch
    {
        "NoValidCandidate" => zh ? "无可用框架镜像" : "no valid Framework image",
        "NoCompatibleHost" => zh ? "没有兼容宿主" : "no compatible host",
        "MissingRequirement" => zh ? "未声明版本范围" : "missing version range",
        "MissingClientAssembly" => zh ? "无宿主入口" : "missing host entry",
        "ProcessOwnerConflict" => zh ? "引导器冲突" : "loader conflict",
        _ when reason.StartsWith("IncompatibleRange", StringComparison.Ordinal) =>
            (zh ? "需要 " : "requires ") + reason["IncompatibleRange".Length..],
        _ when reason.Contains("Conflict", StringComparison.Ordinal) => zh ? "加载器或程序集冲突" : "loader or assembly conflict",
        _ => reason
    };
}
