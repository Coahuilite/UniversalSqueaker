namespace UniversalSqueaker;

public partial class CompSqueaker
{
    public override void CompTick()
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
