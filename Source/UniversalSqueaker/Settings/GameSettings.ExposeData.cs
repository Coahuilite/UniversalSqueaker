using System;
using System.Collections.Generic;
using Verse;

namespace UniversalSqueaker;

/// <summary>Settings v1. Keep the Scribe defaults stable for omitted values and the field names in sync with UsConfigFormat.</summary>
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
        if (Scribe.mode == LoadSaveMode.LoadingVars) settingsLoadedFromFile = true;
        Scribe_Values.Look(ref configurationFormat, UsConfigFormat.MarkerKey, Scribe.mode == LoadSaveMode.LoadingVars ? 0 : UsConfigFormat.Supported, forceSave: true);
        Scribe_Values.Look(ref voicePackMode, "audioMode", SqueakVoicePackMode.Fallback);
        Scribe_Values.Look(ref useFallbackTable, "useFallbackTable", false);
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
        configurationUnreadable = configurationFormat != UsConfigFormat.Supported;
        if (configurationUnreadable) { SqueakLog.ConfigurationUnsupported(configurationFormat); return; }
        voicePackSelections ??= new List<VoicePackSelectionRecord>();
        actionTuning ??= new List<ActionTuningRecord>();
        if (!Enum.IsDefined(typeof(SqueakVoicePackMode), voicePackMode)) voicePackMode = SqueakVoicePackMode.Disabled;
        if (!Enum.IsDefined(typeof(SqueakDevLoggingMode), devLoggingMode)) devLoggingMode = SqueakDevLoggingMode.Auto;
        // Stored as a string, not an enum: removed DLC IDs and unknown values remain readable.
        // Capture repair only: GetSettings runs before the native persistence owner exists and
        // may be off the Unity thread. Main-thread startup queues the existing save funnel once.
#if !US_SPLIT_KERNEL
        if (!UsSwatchIds.IsKnown(uiSwatchId)) { uiSwatchId = UsSwatchIds.Default; appearanceRepairPending = true; }
#endif
        distanceRange = ClampDistanceRange(distanceRange);
        PublishBehaviorConfiguration();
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
