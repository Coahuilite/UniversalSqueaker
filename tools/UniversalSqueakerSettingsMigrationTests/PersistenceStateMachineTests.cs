using System;
using System.IO;
using UniversalSqueaker;
using Verse;

namespace UniversalSqueaker.SettingsMigrationTests;

/// <summary>Direct state-machine verification of production GameSettingsPersistence:
/// debounce Queue/Tick, Scribe-busy and host-busy deferral, unreadable/no-authority refusal,
/// PublishQueuedSettings failure -> PublicationPending repair, and TryCommitBehaviorSource semantics.</summary>
internal static partial class Program
{
    private static void PersistenceStateMachine()
    {
        static void Assert(bool condition, string label) => Check(condition, label, ref failures);
        Scenario("persistence-state-machine-scribe-deferral-and-publication-repair");
        string root = Path.Combine(Path.GetTempPath(), "us-persistence-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string previousConfig = GenFilePaths.ConfigFolderPath;
        bool previousFailPublish = GameRuntime.FailPublish;
        var previousSources = SqueakerRuntime.BehaviorSources;
        var previousMode = Scribe.mode;
        float previousTime = UnityEngine.Time.realtimeSinceStartup;

        try
        {
            GenFilePaths.ConfigFolderPath = root;
            GameRuntime.FailPublish = false;
            Scribe.mode = LoadSaveMode.Inactive;
            UnityEngine.Time.realtimeSinceStartup = 10f;

            var settings = NewSettings();
            settings.globalVolumeFactor = 0.65f;
            bool authority = true;
            bool hostSafe = true;
            var writer = new GameSettingsPersistence(settings, "OfficialFixture", nameof(GameSettings), () => authority, "coahuilite.universalsqueaker");
            writer.SetHostWriteAvailability(() => hostSafe);

            // 1. Queue + debounce: Tick before 0.35s does not write; Tick at >= 0.35s writes native Scribe XML.
            writer.Queue();
            Assert(writer.Dirty && writer.RequestCount == 1 && writer.Generation == 1 && writer.PhysicalSaveCount == 0 && writer.State == SettingsSaveState.Idle,
                "persistence: Queue marks dirty and increments generation/request without immediate disk write");
            UnityEngine.Time.realtimeSinceStartup = 10.2f;
            writer.Tick();
            Assert(writer.Dirty && writer.PhysicalSaveCount == 0,
                "persistence: Tick before debounce window keeps write pending");

            // 2. Scribe-busy deferral: even past debounce and under force=true, non-Inactive Scribe defers safely.
            UnityEngine.Time.realtimeSinceStartup = 11.0f;
            Scribe.mode = LoadSaveMode.Saving;
            writer.Flush(force: true);
            Assert(writer.Dirty && writer.PhysicalSaveCount == 0 && writer.State == SettingsSaveState.Idle,
                "persistence: non-Inactive Scribe.mode defers Flush without losing Dirty flag");

            // 3. Host-busy deferral: canWriteInHost=false defers cleanly.
            Scribe.mode = LoadSaveMode.Inactive;
            hostSafe = false;
            writer.Flush(force: true);
            Assert(writer.Dirty && writer.PhysicalSaveCount == 0,
                "persistence: host write unavailability defers Flush cleanly");

            // 4. Safe frame writes native XML and sets Saved banner (expires after 2.0s).
            hostSafe = true;
            writer.Tick();
            string expectedPath = Path.Combine(root, GenText.SanitizeFilename("Mod_OfficialFixture_GameSettings.xml"));
            Assert(!writer.Dirty && writer.PhysicalSaveCount == 1 && writer.State == SettingsSaveState.Saved
                && writer.StatusVisible(11.5) && File.Exists(expectedPath),
                "persistence: safe Tick writes native ModSettings XML and enters Saved state");

            GameSettings reloaded = null!;
            Scribe.loader.InitLoading(expectedPath);
            Scribe_Deep.Look(ref reloaded, "ModSettings");
            Scribe.loader.FinalizeLoading();
            Assert(Math.Abs(reloaded.globalVolumeFactor - 0.65f) < 0.0001f && !reloaded.IsConfigurationUnreadable,
                "persistence: written native XML round-trips through Scribe with exact values");

            UnityEngine.Time.realtimeSinceStartup = 13.5f;
            writer.Tick();
            Assert(writer.State == SettingsSaveState.Idle && !writer.StatusVisible(13.5),
                "persistence: Saved banner returns to Idle after 2.0s");

            // 5. PublishQueuedSettings failure -> PublicationPending=true -> automatic Tick repair delivers to GameRuntime.
            settings.globalVolumeFactor = 0.42f;
            writer.Queue();
            GameRuntime.FailPublish = true;
            int pubsBefore = GameRuntime.PublishedCount;
            writer.PublishQueuedSettings();
            Assert(writer.PublicationPending && GameRuntime.PublishedCount == pubsBefore,
                "persistence: publish exception sets PublicationPending without reporting runtime delivery");
            writer.Flush(force: true);
            Assert(!writer.Dirty && writer.PhysicalSaveCount == 2 && writer.PublicationPending,
                "persistence: disk save still succeeds while publication repair remains pending");
            GameRuntime.FailPublish = false;
            writer.Tick();
            Assert(!writer.PublicationPending && GameRuntime.PublishedCount == pubsBefore + 1
                && Math.Abs(GameRuntime.LastPublishedVolume - 0.42) < 0.0001,
                "persistence: Tick repairs PublicationPending and delivers updated volume to GameRuntime");

            // 6. TryCommitBehaviorSource distinguishes SettingsWriterBusy, Committed:<pubFailure> (verified on disk!), and clean repair.
            var domain = new BehaviorDomain("Pawn", "", "Human");
            var source = new BehaviorSource
            {
                Id = "example.author/Source",
                Domain = domain,
                Contributions = new() { new() { Action = CoreActions.Work, Values = new BehaviorValues { Volume = 0.55 } } }
            };
            SqueakerRuntime.BehaviorSources = new BehaviorSourceDirectory(new[] { source });

            Scribe.mode = LoadSaveMode.LoadingVars;
            Assert(!writer.TryCommitBehaviorSource(domain, source.Id, out string busyDiag) && busyDiag == "SettingsWriterBusy"
                && settings.behaviorSourcesXml == "",
                "persistence: TryCommitBehaviorSource refuses busy Scribe with SettingsWriterBusy and leaves memory unchanged");
            Scribe.mode = LoadSaveMode.Inactive;

            GameRuntime.FailPublish = true;
            long genBefore = writer.Generation;
            long savesBefore = writer.PhysicalSaveCount;
            int pubsBeforeSource = GameRuntime.PublishedCount;
            bool committedPending = writer.TryCommitBehaviorSource(domain, source.Id, out string pendingDiag);
            Assert(committedPending && pendingDiag.StartsWith("Committed:", StringComparison.Ordinal)
                && writer.Generation == genBefore + 1 && writer.PhysicalSaveCount == savesBefore + 1
                && writer.PublicationPending && GameRuntime.PublishedCount == pubsBeforeSource
                && BehaviorSourceState.FromXml(settings.behaviorSourcesXml).Read(domain).SourceId == source.Id,
                "persistence: TryCommitBehaviorSource commits disk and reports Committed:<reason> when publication fails");

            // Independent disk reload BEFORE Retry() proves staged behaviorSourcesXml (not stale pre-edit XML) reached disk!
            GameSettings reloadedSource = null!;
            Scribe.loader.InitLoading(expectedPath);
            Scribe_Deep.Look(ref reloadedSource, "ModSettings");
            Scribe.loader.FinalizeLoading();
            Assert(BehaviorSourceState.FromXml(reloadedSource.behaviorSourcesXml).Read(domain).SourceId == source.Id,
                "persistence: TryCommitBehaviorSource actually persisted staged behaviorSourcesXml to disk before Retry");

            GameRuntime.FailPublish = false;
            writer.Retry();
            Assert(!writer.PublicationPending && writer.PhysicalSaveCount == savesBefore + 1
                && GameRuntime.PublishedCount == pubsBeforeSource + 1,
                "persistence: Retry repairs publication without redundant disk write and delivers to GameRuntime");

            // 7. Revoked authority or unreadable future format refuses both Queue and TryCommitBehaviorSource.
            authority = false;
            long reqBefore = writer.RequestCount;
            writer.Queue();
            Assert(!writer.WindowWritable && writer.RequestCount == reqBefore
                && !writer.TryCommitBehaviorSource(domain, null, out string authDiag) && authDiag == "SettingsAuthorityUnavailable",
                "persistence: missing write authority blocks Queue and TryCommitBehaviorSource");
            authority = true;

            string futureFile = Path.Combine(root, "future-format.xml");
            File.WriteAllText(futureFile, "<SettingsBlock><ModSettings><responseConfigurationFormat>99</responseConfigurationFormat></ModSettings></SettingsBlock>");
            GameSettings futureSettings = null!;
            Scribe.loader.InitLoading(futureFile);
            Scribe_Deep.Look(ref futureSettings, "ModSettings");
            Scribe.loader.FinalizeLoading();
            var futureWriter = new GameSettingsPersistence(futureSettings, "FutureFixture", nameof(GameSettings), () => true);
            futureWriter.Queue();
            Assert(futureSettings.IsConfigurationUnreadable && !futureWriter.WindowWritable && futureWriter.RequestCount == 0
                && !futureWriter.TryCommitBehaviorSource(domain, null, out string futureDiag) && futureDiag == "ConfigurationUnreadable",
                "persistence: unrecognized future format makes persistence read-only and refuses writes");
        }
        finally
        {
            GenFilePaths.ConfigFolderPath = previousConfig;
            GameRuntime.FailPublish = previousFailPublish;
            SqueakerRuntime.BehaviorSources = previousSources;
            Scribe.mode = previousMode;
            UnityEngine.Time.realtimeSinceStartup = previousTime;
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}
