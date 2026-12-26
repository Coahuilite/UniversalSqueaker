using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Verse;

namespace UniversalSqueaker;

/// <summary>Bind shared game facts once, then publish each product's own settings.</summary>
internal static class GameBootstrap
{
    internal static void Start(Harmony Harmony, IReadOnlyDictionary<string, GameSettingsPersistence> writers)
    {
        foreach (var writer in writers.Values)
            writer.SetHostWriteAvailability(static () => UnityData.IsInMainThread && !LongEventHandler.ShouldWaitForEvent);
        if (writers.TryGetValue(KernelComposition.PackageId, out var official))
            SqueakLog.SettingsOrigin(official.LoadedFromFile ? SqueakSettingsOrigin.LoadedFromFile : SqueakSettingsOrigin.FreshCreated);
        SqueakLog.StartupIdentity();
        Harmony.PatchAll(typeof(GameBootstrap).Assembly);
        UsInstanceOutput.Initialize(Harmony);

        // The first callback appends initialization after native ResolveReferences audio callbacks.
        // Executing LongEventHandler consumes its growing queue; no time delay or polling is involved.
        UsAudioBindings.InitializeAfterNativeAudioResolution(() =>
        {
            try
            {
                // ExecuteWhenFinished is the first main-thread operation in this startup path.
                // Bind before catalog/settings code can call any resolver mutator.
                GameRuntime.InitializeMainThread();
                // OVT-001 (WO-US-OVERVIEW-THEMES-20261015): the BROWSE definition directory is collected
                // and published ONCE here - the definition-ready main-thread entry - never at window
                // creation or first GUI pass. It is independent of the sound catalog below: it answers
                // "what did the game load" and feeds NO admission, NO comp mount, NO routing authority.
                if (official != null) RaceDefinitionCatalog.CollectAndPublish();
                UsAudioBindings.Publish();
                SqueakerRuntime.Initialize();
                KernelComposition.RecoverWorkshopSelections();
                SqueakXenotypeCatalog.Refresh();
                VoicePackCompAttach.Apply(SqueakXenotypeCatalog.Current, SqueakerRuntime.DeclaredRaces);
                foreach (var writer in writers.Values)
                {
                    try
                    {
                        var settings = writer.LocalSettings;
                        if (!writer.WindowWritable || settings.RuntimeDomain is not { } runtime) continue;
                        if (!settings.TryRefreshBehaviorSources(runtime.BehaviorSources, writer.AcceptStartupBehaviorCandidate, out string failure))
                            SqueakLog.BehaviorRefreshPaused(writer.PackageId + ":" + failure);
                        settings.ApplyToRuntime();
                        if (settings.ConsumeAppearanceRepair()) writer.QueueStartupRepair();
                        writer.Flush(true);
                        if (writer == official) settings.ApplySettingsRuntimeSideEffects(false);
                    }
                    catch (Exception error) when (SqueakLog.IsOrdinary(error))
                    {
                        KernelComposition.DeclineSettings(writer, error);
                    }
                }
                // Definitions, final native audio, comp admission and the configuration snapshot are ready.
                // Ordinary activation is process setup, never a side effect of selecting a pack or opening UI.
                SqueakerRuntime.InstallOrdinaryPolicy(UsResponsePolicy.CreateOrdinary());
                GameSettingsMaintenance.Start(writers.Values.Where(w => w.WindowWritable).ToArray());
                SqueakLog.StartupReady(Harmony.GetPatchedMethods().Count());
                KernelComposition.ReadyToServe();
            }
            catch (Exception error)
            {
                // A late native audio/definition initialization failure is still a failed
                // binding, not an exception that the game's remaining startup must handle.
                KernelComposition.Fail("KernelInitializationFailed:" + error.GetType().Name);
            }
        });
    }
}
