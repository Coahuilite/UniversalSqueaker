using System;
using System.Collections.Generic;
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
    bool Notify(Pawn pawn, string action);
    BehaviorOverrideResult QueueOverride(string family, string targetNamespace, string target, string child,
        string action, BehaviorValues values, out string diagnostic);
    BehaviorOverrideResult CommitOverride(string family, string targetNamespace, string target, string child,
        string action, BehaviorValues values, out string diagnostic);
    bool MainMenuEntry { get; }
    bool OptionsEntry { get; }
    float Volume { get; }
    bool ConfigurationReadable { get; }
    IReadOnlyList<BasicDomain> Domains();
    void SetVolume(Guid session, float value);
    bool SetPack(Guid session, string race, string child, string key, bool enabled);
    bool TryClose(Guid session, bool retry, out string reason);
    bool TryDiscard(Guid session, out string reason);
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

internal sealed class BasicPack
{
    internal readonly string Key, Label;
    internal readonly bool Selected, Available;
    internal BasicPack(string key, string label, bool selected, bool available)
    { Key = key; Label = label; Selected = selected; Available = available; }
}

internal sealed class BasicDomain
{
    internal readonly string Race, Child, Label, Status;
    internal readonly bool Editable;
    internal readonly IReadOnlyList<BasicPack> Packs;
    internal BasicDomain(string race, string child, string label, string status, bool editable, IReadOnlyList<BasicPack> packs)
    { Race = race; Child = child; Label = label; Status = status; Editable = editable; Packs = packs; }
}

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
        DiscoveryRuntime.Kernel?.Spawn(this);
    }
    public override void CompTick()
    {
        if (DiscoveryRuntime.Ready) DiscoveryRuntime.Kernel?.Tick(this);
    }
    public override void PostDestroy(DestroyMode mode, Map previousMap)
    {
        DiscoveryRuntime.Kernel?.Destroy(this, previousMap);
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
}

/// <summary>Existing author entry. A processed input still does not promise playback.</summary>
public static class SqueakerNotifications
{
    private static readonly Dictionary<string, NotificationContract> declarations = new(StringComparer.Ordinal);
    internal static IEnumerable<NotificationContract> Declarations => declarations.Values;

    public static string SubjectKey(Pawn subject) => subject == null ? throw new ArgumentNullException(nameof(subject))
        : "Pawn/" + subject.thingIDNumber.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public static void Declare(NotificationContract contract)
    {
        if (contract == null) throw new ArgumentNullException(nameof(contract));
        if (declarations.ContainsKey(contract.ActionId)) throw new ArgumentException("Notification already declared: " + contract.ActionId);
        var kernel = DiscoveryRuntime.Kernel ?? throw new InvalidOperationException("US Kernel unavailable");
        if (!kernel.Declare(contract)) throw new ArgumentException("Notification declaration rejected: " + contract.ActionId);
        declarations.Add(contract.ActionId, contract);
    }

    public static bool TryProcess(Pawn subject, NotificationContract contract)
    {
        if (subject == null) throw new ArgumentNullException(nameof(subject));
        if (contract == null || !declarations.TryGetValue(contract.ActionId, out var registered) || !ReferenceEquals(contract, registered)) return false;
        return DiscoveryRuntime.Ready && DiscoveryRuntime.Kernel?.Notify(subject, contract.ActionId) == true;
    }

    public static bool TryProcess(Pawn subject, string actionId)
    {
        if (subject == null) throw new ArgumentNullException(nameof(subject));
        return DiscoveryRuntime.Ready && AuthorXml.ActionId(actionId) && DiscoveryRuntime.Kernel?.Notify(subject, actionId) == true;
    }
}
