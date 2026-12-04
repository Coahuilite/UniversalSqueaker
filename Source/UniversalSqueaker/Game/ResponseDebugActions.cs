using LudeonTK;
using Verse;

namespace UniversalSqueaker;

public static class ResponseDebugActions
{
#if US_DEV
    private static readonly UsDevelopmentPolicy fixture = new(20, 40, 120, 120, 120, 1, 1,
        equipQualification: UsEquipQualification.PlayerCoreEquip, interactionIntervalSeconds: 0);

#if !US_SPLIT_KERNEL
    [DebugAction("Universal Squeaker", "S4AB-S5 GLOBAL Dev candidate: W20 H40 simI120 interactionSeconds0 spread120 p1 N/speed1; Equip=PlayerCoreEquip (explicit Dev)", actionType = DebugActionType.Action, allowedGameStates = AllowedGameStates.PlayingOnMap)]
#endif
    public static void SelectCandidate()
    {
        SqueakerRuntime.SelectDevelopmentPolicy(fixture);
    }
#endif
}
