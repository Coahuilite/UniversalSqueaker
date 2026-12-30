using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Verse
{
    public sealed class ModAssemblyHandler
    {
        public List<Assembly> loadedAssemblies = new();
    }

    public sealed class ModContentPack
    {
        public string PackageId = "";
        public string PackageIdPlayerFacing = "";
        public string RootDir = "";
        public List<string> foldersToLoadDescendingOrder = new();
        public ModAssemblyHandler assemblies = new();
    }

    public abstract class Mod
    {
        public ModContentPack Content { get; }
        protected Mod(ModContentPack content) => Content = content;
        public virtual string SettingsCategory() => "";
    }

    public static class LoadedModManager
    {
        public static List<ModContentPack> RunningModsListForReading = new();
    }
}

namespace UniversalSqueaker
{
    internal interface INativeKernel { }

    internal static class DiscoveryRuntime
    {
        internal static bool Ready;
        internal static INativeKernel? Kernel;
        internal static string Failure = "";
    }

    internal static class SqueakLogSink
    {
        internal static readonly List<(int Level, string Text)> Emitted = new();
        internal static void Emit(int level, string text) => Emitted.Add((level, text));
    }
}

namespace UniversalSqueaker.Hosting
{
    internal static class UsLocatorEntry
    {
        internal static readonly List<(int Level, string Message)> Reports = new();
        internal static readonly List<(string PackageId, string Reason)> Warnings = new();

        internal static void Reset()
        {
            Reports.Clear();
            Warnings.Clear();
        }

        internal static void Report(int level, string message) => Reports.Add((level, message));
        internal static void Warn(string id, string reason) => Warnings.Add((id, reason));
        internal static void Warn(IEnumerable<string> ids, string reason)
        {
            foreach (var id in ids) Warnings.Add((id, reason));
        }
        internal static UsHostBinding Attach(Verse.ModContentPack content, Assembly caller)
            => throw new NotSupportedException("Attach is exercised via BootstrapContext in offline Hosting tests.");
    }

    /// <summary>Executes Resolve from UniversalSqueaker.Bootstrap.dll (a distinct CLR assembly from the host)
    /// so UsHostBinding's Assembly.GetCallingAssembly() caller-identity guard is proven independently.</summary>
    internal static class ForeignCallerProbe
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Delegate? InvokeResolve(UsHostBinding binding, string id, int major)
            => binding.Resolve(id, major);
    }
}
