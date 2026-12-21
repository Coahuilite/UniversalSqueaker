using Verse;

namespace UniversalSqueaker;

/// <summary>Normal native discovery shell; response state and output are owned by the elected Kernel.</summary>
public partial class CompSqueaker : ThingComp
{
    internal Pawn RegisteredPawn => (Pawn)parent;
    public override void PostSpawnSetup(bool respawningAfterLoad)
    {
        base.PostSpawnSetup(respawningAfterLoad);
        if (parent is Pawn) DiscoveryRuntime.Kernel?.Spawn(this);
    }
    public override void CompTick()
    {
        if (parent is Pawn && DiscoveryRuntime.Ready) DiscoveryRuntime.Kernel?.Tick(this);
    }
    public override void PostDestroy(DestroyMode mode, Map previousMap)
    {
        if (parent is Pawn) DiscoveryRuntime.Kernel?.Destroy(this, previousMap);
        base.PostDestroy(mode, previousMap);
    }
}
