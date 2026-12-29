#nullable disable
using System;
using System.Collections.Generic;
using HarmonyLib;
using Verse;
namespace UniversalSqueaker
{
    public enum SqueakDevLoggingMode { Auto, Enabled, Disabled }
    public static class SqueakLog
    {
        public static bool EffectiveDevLogging { get; private set; }
        public static void Configure(SqueakDevLoggingMode mode) => EffectiveDevLogging = mode != SqueakDevLoggingMode.Disabled;
        public static void ResetSession() { }
        public static void LoggingModeChanged(SqueakDevLoggingMode mode, bool enabled) { }
        public static void SettingsSaveFailed(long generation, string reason) { }
        public static void PublicationRepairFailed(string reason) { }
        public static void BehaviorCandidateFailed(string reason) { }
        public static void ConfigurationUnsupported(int format) { }
    }
    // Minimal queue-forwarding bridge for GameSettings.QueuePersistence() under !US_OFFICIAL.
    // Replaces the retired 54-line fake SqueakerMod shell; removed in 0.9.x with RuntimeSettingsOwner.
    internal sealed class SqueakerMod
    {
        private readonly GameSettingsPersistence writer;
        private SqueakerMod(GameSettingsPersistence writer) => this.writer = writer;
        internal static SqueakerMod Instance { get; private set; }
        internal void QueueSettingsSave() => writer.Queue();
        internal static IDisposable BindQueue(GameSettingsPersistence writer)
        {
            var previous = Instance;
            Instance = new SqueakerMod(writer);
            return new Restore(previous);
        }
        private sealed class Restore : IDisposable
        {
            private readonly SqueakerMod previous;
            public Restore(SqueakerMod previous) => this.previous = previous;
            public void Dispose() => Instance = previous;
        }
    }
    public static class SqueakerRuntime
    {
        public static BehaviorSourceDirectory BehaviorSources = new(Array.Empty<BehaviorSource>());
        internal static bool ImplementationAvailable(string key) => true;
    }
    public sealed class SqueakXenotypeCatalogSnapshot
    {
        public IReadOnlyList<string> RaceDefNames = Array.Empty<string>();
        public Dictionary<string, object> XenotypeByDefName = new();
        public IEnumerable<VoicePackInfo> GetVoicePackDomainPacks(SqueakVoicePackScope scope, string target) => Array.Empty<VoicePackInfo>();
    }
    public static class SqueakXenotypeCatalog
    {
        public static SqueakXenotypeCatalogSnapshot Current = new();
        public static void Refresh(GameSettings settings) { }
    }
    public static class ModsConfig { public static bool BiotechActive; }
    public static class GameRuntime
    {
        public static bool FailPublish;
        public static int PublishedCount;
        public static double LastPublishedVolume;
        public static void PublishConfiguration(GameSettings settings)
        {
            if (FailPublish) throw new InvalidOperationException("injected native publication failure");
            settings.PublishBehaviorConfiguration();
            PublishedCount++;
            LastPublishedVolume = settings.CaptureBehaviorConfiguration().SystemVolume;
        }
    }
    public static class Patch_DebugTabMenu_Actions { public static void SetEnabled(bool enabled) { } }
    public static class SqueakDebug { public static bool ShowCameraIndicator; }
    public class CompSqueaker { public static void ApplyDistanceRange(FloatRange range) { } }
}
