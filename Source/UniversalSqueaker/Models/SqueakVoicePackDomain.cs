namespace UniversalSqueaker;

// 包域枚举（零 Verse 引用，自 SqueakVoicePackModels.cs 提取）。

public enum SqueakVoicePackScope
{
    Unspecified = 0,
    Race = 1,
    Xenotype = 2,
    Thing = 3,
    WorldObject = 4
}

#if !US_FRAMEWORK
/// <summary>Domain scan state (PURE enum - the whole UI and the kernel speak it).
/// (Moved next to the other routing vocabulary so zero-game harnesses can compile it.)</summary>
public enum SqueakVoicePackDomainState { Available, Dormant, TargetUnavailable, Orphan }

/// <summary>Camera-height attenuation quick presets. Zero-Verse enum; the settings class consumes it.</summary>
public enum SqueakDistancePreset
{
    Conservative,
    Balanced,
    Strong,
    Custom
}

/// <summary>Typed selector for the Packs-page domain filter chips.</summary>
public enum SqueakDomainFilterKind
{
    EnabledOnly,
    ConflictOnly,
    OrphanOnly
}
#endif
