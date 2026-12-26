using System;
using System.Collections.Generic;
using Verse;

namespace UniversalSqueaker;

/// <summary>Read v1 and v2, always stage v2. Keep omitted defaults in sync with UsConfigFormat.</summary>
public partial class GameSettings
{
    private int configurationFormat = UsConfigFormat.Supported;
    private bool configurationUnreadable;
    private bool settingsLoadedFromFile;
    private bool appearanceRepairPending;
    internal bool ConsumeAppearanceRepair()
    { bool pending = appearanceRepairPending; appearanceRepairPending = false; return pending; }
    public bool allowEasterEggSounds;
    internal bool SettingsLoadedFromFile => settingsLoadedFromFile;
    internal bool IsConfigurationUnreadable => configurationUnreadable;

    public override void ExposeData()
    {
        base.ExposeData();
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            // Staging can fail. Never advance the loaded document's identity here.
            int format = UsConfigFormat.Supported;
            Scribe_Values.Look(ref format, UsConfigFormat.MarkerKey, 0, forceSave: true);
            Scribe_Values.Look(ref enabled, "enabled", true, forceSave: true);
        }
        else if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            Scribe_Values.Look(ref configurationFormat, UsConfigFormat.MarkerKey, 0);
            if (configurationFormat == UsConfigFormat.Legacy)
            {
                // Only omission meant the v1 default. Vanilla, Disabled and unknown
                // values (including numeric text) must never activate assigned packs.
                string? mode = Scribe.loader.curXmlParent["audioMode"]?.InnerText;
                enabled = mode is null or "Fallback" or "Remix";
            }
            else
                Scribe_Values.Look(ref enabled, "enabled", false);
        }
        Scribe_Values.Look(ref globalVolumeFactor, "outputVolume", 1f);
        Scribe_Values.Look(ref activity, "activity", 1d);
        Scribe_Values.Look(ref scaleFrequencyWithTalking, "talkingFrequency", true);
        Scribe_Values.Look(ref distancePreset, "distancePreset", SqueakDistancePreset.Balanced);
        Scribe_Values.Look(ref distanceRange, "outputDistance", GetDistancePresetRange(SqueakDistancePreset.Balanced));
        Scribe_Values.Look(ref allowEasterEggSounds, "eggParticipation", false);
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            string savedSources = StagedBehaviorSourcesXml ?? behaviorSourcesXml;
            var savedTuning = StagedActionTuning ?? actionTuning;
            Scribe_Values.Look(ref savedSources, "behaviorSources", "");
#if US_SPLIT_KERNEL
            WriteKnownRows(voicePackSelections, "audioSelections");
            WriteKnownRows(savedTuning, "playerResponses");
#else
            Scribe_Collections.Look(ref voicePackSelections, "audioSelections", LookMode.Deep);
            Scribe_Collections.Look(ref savedTuning, "playerResponses", LookMode.Deep);
#endif
        }
        else
        {
            Scribe_Values.Look(ref behaviorSourcesXml, "behaviorSources", "");
            Scribe_Collections.Look(ref voicePackSelections, "audioSelections", LookMode.Deep);
            Scribe_Collections.Look(ref actionTuning, "playerResponses", LookMode.Deep);
        }
        Scribe_Values.Look(ref localizeDebugActions, "localizedDebugMenu", false);
        Scribe_Values.Look(ref showCameraIndicator, "cameraIndicator", false);
        Scribe_Values.Look(ref devLoggingMode, "diagnosticLogging", SqueakDevLoggingMode.Auto);
        Scribe_Values.Look(ref uiSwatchId, "appearanceSwatch", "core");
        Scribe_Values.Look(ref uiIntroCollapsed, "overviewIntroCollapsed", false);
        Scribe_Values.Look(ref showMainMenuEntry, "showMainMenuEntry", true);
        Scribe_Values.Look(ref showOptionsEntry, "showOptionsEntry", true);
        Scribe_Values.Look(ref moveWholeWindow, "moveWholeWindow", false);
        if (Scribe.mode != LoadSaveMode.PostLoadInit) return;
        configurationUnreadable = configurationFormat is not (UsConfigFormat.Legacy or UsConfigFormat.Supported);
        if (configurationUnreadable) { SqueakLog.ConfigurationUnsupported(configurationFormat); return; }
        voicePackSelections ??= new List<VoicePackSelectionRecord>();
        actionTuning ??= new List<ActionTuningRecord>();
        if (!Enum.IsDefined(typeof(SqueakDevLoggingMode), devLoggingMode)) devLoggingMode = SqueakDevLoggingMode.Auto;
        // Stored as a string, not an enum: removed DLC IDs and unknown values remain readable.
        // Capture repair only: GetSettings runs before the native persistence owner exists and
        // may be off the Unity thread. Main-thread startup queues the existing save funnel once.
#if !US_SPLIT_KERNEL
        if (!UsSwatchIds.IsKnown(uiSwatchId)) { uiSwatchId = UsSwatchIds.Default; appearanceRepairPending = configurationFormat == UsConfigFormat.Supported; }
#endif
        distanceRange = ClampDistanceRange(distanceRange);
        PublishBehaviorConfiguration();
        settingsLoadedFromFile = true;
    }
#if US_SPLIT_KERNEL
    // Our own concrete value rows have no native cross-references. Retain the Scribe list shape,
    // but never use the native Deep writer's catch-and-log boundary to suppress row failures.
    internal static void WriteKnownRows<T>(List<T> rows, string label) where T : class, IExposable
    {
        if (!Scribe.EnterNode(label)) throw new System.IO.IOException("SettingsListUnavailable:" + label);
        try
        {
            if (rows == null) { Scribe.saver.WriteAttribute("IsNull", "True"); return; }
            foreach (var row in rows)
            {
                if (row == null || row.GetType() != typeof(T)) throw new System.IO.InvalidDataException("UnknownSettingsRow:" + label);
                if (!Scribe.EnterNode("li")) throw new System.IO.IOException("SettingsRowUnavailable:" + label);
                try { row.ExposeData(); }
                finally { Scribe.ExitNode(); }
            }
        }
        finally { Scribe.ExitNode(); }
    }
#endif
}
