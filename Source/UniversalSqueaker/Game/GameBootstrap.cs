using System;
using System.Linq;
using HarmonyLib;

namespace UniversalSqueaker;

internal static class GameBootstrap
{
    internal static void Start(Harmony harmony)
    {
        SqueakLog.Configure(SqueakDevLoggingMode.Auto);
        SqueakLog.StartupIdentity();
        harmony.PatchAll(typeof(GameBootstrap).Assembly);
        UsInstanceOutput.Initialize(harmony);
        // Run after native ResolveReferences audio callbacks. No product writer, default
        // configuration or presentation is needed for native service initialization.
        UsAudioBindings.InitializeAfterNativeAudioResolution(() =>
        {
            try
            {
                GameRuntime.InitializeMainThread();
                UsAudioBindings.Publish();
                SqueakerRuntime.Initialize();
                SqueakXenotypeCatalog.Refresh();
                GameRuntime.PublishDefinitions();
                VoicePackCompAttach.Apply(SqueakXenotypeCatalog.Current, SqueakerRuntime.DeclaredRaces);
                SqueakerRuntime.InstallOrdinaryPolicy(UsResponsePolicy.CreateOrdinary());
                KernelComposition.SupplyCatalogs();
                SqueakLog.StartupReady(harmony.GetPatchedMethods().Count());
            }
            catch (Exception error)
            {
                KernelComposition.Fail("FrameworkInitializationFailed:" + error.GetType().Name);
            }
        });
    }
}
