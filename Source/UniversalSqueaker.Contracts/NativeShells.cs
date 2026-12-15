using System;
using System.Collections.Generic;
using RimWorld.Planet;
using UniversalSqueaker.Authoring;
using Verse;

namespace UniversalSqueaker;

// Only the elected Kernel implements this internal native shell port. It is not a new
// external author extension API and no implementation object escapes through public declarations.
internal interface INativeKernel
{
    void Spawn(CompSqueaker comp);
    void Destroy(CompSqueaker comp, Map map);
    void Tick(CompSqueaker comp);
    void Reset();
    void Ready(Game game);
    bool Declare(NotificationContract contract);
    bool Notify(Thing subject, string action);
    bool Notify(WorldObject subject, string action);
    void MaintainObjects();
    BehaviorOverrideResult QueueOverride(string family, string targetNamespace, string target, string child,
        string action, BehaviorValues values, out string diagnostic);
    BehaviorOverrideResult CommitOverride(string family, string targetNamespace, string target, string child,
        string action, BehaviorValues values, out string diagnostic);
    bool MainMenuEntry { get; }
    bool OptionsEntry { get; }
    OutputStatus EntryStatus { get; }
    bool SuggestPackAssignment { get; }
    IUsSettingsSession OpenSettings(Guid session);
    void Flush();
#if US_DEV
    void SelectDevelopmentCandidate();
#endif
}

#if US_DEV
public static class ResponseDebugActions
{
    [LudeonTK.DebugAction("Universal Squeaker", "S4AB-S5 GLOBAL Dev candidate: W20 H40 simI120 interactionSeconds0 spread120 p1 N/speed1; Equip=PlayerCoreEquip (explicit Dev)", actionType = LudeonTK.DebugActionType.Action, allowedGameStates = LudeonTK.AllowedGameStates.PlayingOnMap)]
    public static void SelectCandidate()
    {
        if (DiscoveryRuntime.Ready) DiscoveryRuntime.Kernel?.SelectDevelopmentCandidate();
    }
}
#endif

internal static class DiscoveryRuntime
{
    internal static INativeKernel? Kernel { get; set; }
    internal static bool Ready { get; set; }
    internal static string Failure { get; set; } = "KernelNotReady";
    internal static Action<int, string>? LogEmit { get; set; }
}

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

public sealed class ResponseSessionLifecycle : GameComponent
{
    private readonly Game game;
    public ResponseSessionLifecycle(Game game)
    {
        DiscoveryRuntime.Kernel?.Reset();
        this.game = game;
    }

    public override void StartedNewGame() => DiscoveryRuntime.Kernel?.Ready(game);
    public override void LoadedGame() => DiscoveryRuntime.Kernel?.Ready(game);
    public override void GameComponentTick()
    {
        if (DiscoveryRuntime.Ready && ReferenceEquals(Current.Game, game))
            DiscoveryRuntime.Kernel?.MaintainObjects();
    }
}

/// <summary>Existing author entry. A processed input still does not promise playback.</summary>
public static class SqueakerNotifications
{
    private static readonly Dictionary<string, NotificationContract> declarations = new(StringComparer.Ordinal);
    internal static IEnumerable<NotificationContract> Declarations => declarations.Values;

    public static string SubjectKey(Pawn subject) => subject == null ? throw new ArgumentNullException(nameof(subject))
        : "Pawn/" + subject.thingIDNumber.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public static string SubjectKey(Thing subject) => subject == null ? throw new ArgumentNullException(nameof(subject))
        : subject is Pawn pawn ? SubjectKey(pawn)
        : "Thing/" + subject.thingIDNumber.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public static string WorldObjectKey(WorldObject subject) => subject == null ? throw new ArgumentNullException(nameof(subject))
        : "WorldObject/" + subject.ID.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public static void Declare(NotificationContract contract)
    {
        if (contract == null) throw new ArgumentNullException(nameof(contract));
        if (declarations.ContainsKey(contract.ActionId)) throw new ArgumentException("Notification already declared: " + contract.ActionId);
        var kernel = DiscoveryRuntime.Kernel ?? throw new InvalidOperationException("US Kernel unavailable");
        if (!kernel.Declare(contract)) throw new ArgumentException("Notification declaration rejected: " + contract.ActionId);
        declarations.Add(contract.ActionId, contract);
    }

    public static bool TryProcess(Pawn subject, NotificationContract contract)
        => TryProcess((Thing)subject, contract);

    public static bool TryProcess(Pawn subject, string actionId)
        => TryProcess((Thing)subject, actionId);

    private static bool Registered(NotificationContract contract) => contract != null
        && declarations.TryGetValue(contract.ActionId, out var registered) && ReferenceEquals(contract, registered);

    public static bool TryProcess(Thing subject, NotificationContract contract)
    {
        if (subject == null) throw new ArgumentNullException(nameof(subject));
        return Registered(contract) && TryProcess(subject, contract.ActionId);
    }

    public static bool TryProcess(Thing subject, string actionId)
    {
        if (subject == null) throw new ArgumentNullException(nameof(subject));
        return DiscoveryRuntime.Ready && AuthorXml.ActionId(actionId) && DiscoveryRuntime.Kernel?.Notify(subject, actionId) == true;
    }

    // Keep untyped null calls to the original Pawn overloads unambiguous.
    public static bool TryProcessWorldObject(WorldObject subject, NotificationContract contract)
    {
        if (subject == null) throw new ArgumentNullException(nameof(subject));
        return Registered(contract) && TryProcessWorldObject(subject, contract.ActionId);
    }

    public static bool TryProcessWorldObject(WorldObject subject, string actionId)
    {
        if (subject == null) throw new ArgumentNullException(nameof(subject));
        return DiscoveryRuntime.Ready && AuthorXml.ActionId(actionId) && DiscoveryRuntime.Kernel?.Notify(subject, actionId) == true;
    }
}
