using System;
using System.Collections.Generic;
using Verse;

namespace UniversalSqueaker;

/// <summary>Native v2 ModSettings serialization. Future or unrecognized formats stay read-only.</summary>
public partial class GameSettings
{
    internal const string FormatMarkerKey = "responseConfigurationFormat";
    internal const int CurrentFormat = 2;

    private int configurationFormat = CurrentFormat;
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
            int format = CurrentFormat;
            Scribe_Values.Look(ref format, FormatMarkerKey, 0, forceSave: true);
            Scribe_Values.Look(ref enabled, "enabled", true, forceSave: true);
        }
        else if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            Scribe_Values.Look(ref configurationFormat, FormatMarkerKey, 0);
            Scribe_Values.Look(ref enabled, "enabled", true);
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
            Scribe_Collections.Look(ref voicePackSelections, "audioSelections", LookMode.Deep);
            Scribe_Collections.Look(ref savedTuning, "playerResponses", LookMode.Deep);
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
        configurationUnreadable = configurationFormat != CurrentFormat;
        if (configurationUnreadable) { SqueakLog.ConfigurationUnsupported(configurationFormat); return; }
        voicePackSelections ??= new List<VoicePackSelectionRecord>();
        actionTuning ??= new List<ActionTuningRecord>();
        if (!Enum.IsDefined(typeof(SqueakDevLoggingMode), devLoggingMode)) devLoggingMode = SqueakDevLoggingMode.Auto;
#if !US_OFFICIAL
        if (!UsSwatchIds.IsKnown(uiSwatchId)) { uiSwatchId = UsSwatchIds.Default; appearanceRepairPending = true; }
#endif
        distanceRange = ClampDistanceRange(distanceRange);
        PublishBehaviorConfiguration();
        settingsLoadedFromFile = true;
    }
}
