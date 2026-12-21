namespace UniversalSqueaker;

#if US_SPLIT_KERNEL
internal partial class PawnCompRuntime
#else
public partial class CompSqueaker
#endif
{
#if US_SPLIT_KERNEL
    internal static PawnCompRuntime? For(Verse.Pawn pawn)
    {
        var native = pawn.GetComp<NativeCompSqueaker>();
        return native == null ? null : For(native);
    }
    internal void CompTick()
#else
    internal static CompSqueaker? For(Verse.Pawn pawn) => pawn.GetComp<CompSqueaker>();
    public override void CompTick()
#endif
    {
        SynchronizePeriodicMembership();
        SqueakerRuntime.TryTick(Pawn);
    }

    internal void NotifyObservedByKey(string actionKey, SqueakTriggerOrigin origin, SqueakInvocationSource source, string evidence,
        Responses.InteractionOpportunity? interaction = null)
    {
        SqueakerRuntime.TryObservedEvent(Pawn, SynchronizePeriodicMembership, actionKey, origin, source, evidence, interaction);
    }
}
