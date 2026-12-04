using System;
using System.Globalization;
using RimWorld;
using Verse;

namespace UniversalSqueaker;

/// <summary>Production notification callers shared by the native hooks and the controlled fixture.</summary>
#if US_SPLIT_KERNEL
internal partial class PawnCompRuntime
#else
public partial class CompSqueaker
#endif
{
    // F-02/DIAG-03: detail preparation stays behind the effective diagnostics gate; a gate or formatting
    // failure degrades to empty string and never blocks the business notification itself.
    private bool TryWantsDetailedDiagnostics()
    {
        try { return WantsDetailedDiagnostics; }
        catch (Exception error) when (SqueakLog.IsOrdinary(error)) { return false; }
    }
    private string SafeEvidence(Func<string> build)
    {
        if (!TryWantsDetailedDiagnostics()) return "";
        try { return build(); }
        catch (Exception error) when (SqueakLog.IsOrdinary(error)) { return ""; }
    }
    internal void Notify_Wounded(float? totalDamageDealt = null) => NotifyExternal(CoreActions.Wounded,
        SqueakTriggerOrigin.Wounded, SqueakInvocationSource.StateEvent,
        SafeEvidence(() => totalDamageDealt.HasValue ? "Pawn.PostApplyDamage:Returned,totalDamageDealt=" + totalDamageDealt.Value.ToString(CultureInfo.InvariantCulture) : "CallerSupplied:Wounded"));
    internal void Notify_Select(Responses.InteractionOpportunity opportunity)
        => NotifyObservedByKey(CoreActions.Select, SqueakTriggerOrigin.Select, SqueakInvocationSource.PlayerSelection,
            "Selector:AcceptedFeedback", opportunity);
    internal void Notify_Death() => NotifyExternal(CoreActions.Death, SqueakTriggerOrigin.Death,
        SqueakInvocationSource.StateEvent, "Pawn.Kill:Entering");
    internal void Notify_Draft(bool drafted, Responses.InteractionOpportunity opportunity)
        => NotifyObservedByKey(drafted ? CoreActions.Draft : CoreActions.Undraft,
            drafted ? SqueakTriggerOrigin.Draft : SqueakTriggerOrigin.Undraft, SqueakInvocationSource.ActiveCommand,
            SafeEvidence(() => "DraftGizmo:Changed:" + !drafted + "->" + drafted), opportunity);
    internal void Notify_Attack(string mechanism = "CallerSupplied") => NotifyExternal(CoreActions.Attack,
        SqueakTriggerOrigin.Attack, Pawn.IsPlayerControlled && Pawn.CurJob?.playerForced == true
            ? SqueakInvocationSource.ActiveCommand : SqueakInvocationSource.StateEvent,
        SafeEvidence(() => "AttackExecution:" + mechanism));
    internal void Notify_Equip(ThingWithComps equipment) => NotifyExternal(CoreActions.Equip,
        SqueakTriggerOrigin.Equip, Pawn.IsPlayerControlled && Pawn.CurJob?.playerForced == true && Pawn.CurJob.def == JobDefOf.Equip
            ? SqueakInvocationSource.ActiveCommand : SqueakInvocationSource.StateEvent,
        SafeEvidence(() => "Pawn_EquipmentTracker.Notify_EquipmentAdded:Returned,wearer=" + Pawn.ThingID + ",item=" + equipment?.ThingID));
    internal void Notify_MentalBreak(string mechanism = "CallerSupplied") => NotifyExternal(CoreActions.MentalBreak, SqueakTriggerOrigin.MentalBreak,
        SqueakInvocationSource.StateEvent, SafeEvidence(() => "MentalBreak:" + mechanism + ":True"));

    private void NotifyExternal(string action, SqueakTriggerOrigin origin, SqueakInvocationSource source, string evidence)
        => NotifyObservedByKey(action, origin, source, evidence);
}
