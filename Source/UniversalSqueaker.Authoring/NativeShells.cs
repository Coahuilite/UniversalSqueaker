using System.Reflection;
using System.Runtime.CompilerServices;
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
    void Spawn(ThingComp comp);
    void Destroy(ThingComp comp, Map map);
    void Tick(ThingComp comp);
    bool Declare(NotificationContract contract);
    bool Notify(Thing subject, string action);
    bool Notify(WorldObject subject, string action);
    BehaviorOverrideResult QueueOverride(Assembly caller, string family, string targetNamespace, string target, string child,
        string action, BehaviorValues values, out string diagnostic);
    BehaviorOverrideResult CommitOverride(Assembly caller, string family, string targetNamespace, string target, string child,
        string action, BehaviorValues values, out string diagnostic);
    OwnPackResult OwnPack(Assembly caller, string defName, bool? enabled);
    bool MainMenuEntry { get; }
    bool OptionsEntry { get; }
    OutputStatus EntryStatus { get; }
    bool SuggestPackAssignment { get; }
    IUsRuntimeSettings OpenSettings(Guid session);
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
    // Installed by the elected host before attaching any client or collecting definitions.
    internal static Func<string, bool>? AcceptsPackage = null;
    internal static Func<Assembly, bool>? AcceptsCaller = null;
    internal static bool Admits(Assembly caller) => AcceptsCaller?.Invoke(caller) == true;
    internal static Action<IRootAudioHost>? InitializeRootSource = null;
    internal static INativeKernel? Kernel { get; set; }
    internal static bool Ready { get; set; }
    internal static string Failure { get; set; } = "KernelNotReady";
    internal static Action<int, string>? LogEmit { get; set; }
}

/// <summary>Existing author entry. A processed input still does not promise playback.</summary>
public static class SqueakerNotifications
{
    // Preserve every claim for the Kernel's joint XML/C# conflict pass. Only a
    // unique ID can identify a contract for the object overloads of TryProcess.
    private static readonly List<NotificationContract> claims = new();
    private static readonly Dictionary<string, NotificationContract?> declarations = new(StringComparer.Ordinal);
    private static bool declarationsClosed;

    // Action IDs and sound mappings are collected together, once per process. A return
    // to the main menu does not open another definition phase.
    internal static IEnumerable<NotificationContract> CloseDeclarations()
    {
        lock (declarations)
        {
            declarationsClosed = true;
            return claims;
        }
    }

    public static string SubjectKey(Pawn subject) => subject == null ? throw new ArgumentNullException(nameof(subject))
        : "Pawn/" + subject.thingIDNumber.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public static string SubjectKey(Thing subject) => subject == null ? throw new ArgumentNullException(nameof(subject))
        : subject is Pawn pawn ? SubjectKey(pawn)
        : "Thing/" + subject.thingIDNumber.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public static string WorldObjectKey(WorldObject subject) => subject == null ? throw new ArgumentNullException(nameof(subject))
        : "WorldObject/" + subject.ID.ToString(System.Globalization.CultureInfo.InvariantCulture);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Declare(NotificationContract contract)
    {
        if (contract == null) throw new ArgumentNullException(nameof(contract));
        if (!DiscoveryRuntime.Admits(Assembly.GetCallingAssembly()))
            throw new InvalidOperationException("US caller unavailable");
        lock (declarations)
        {
            if (declarationsClosed) throw new InvalidOperationException("NotificationDeclarationRequiresDefinitionPhase");
            var kernel = DiscoveryRuntime.Kernel ?? throw new InvalidOperationException("US Kernel unavailable");
            if (declarations.ContainsKey(contract.ActionId))
            {
                // Keep the key reserved even for a third claimant. Do not let
                // constructor order choose a winner or abort the later host.
                declarations[contract.ActionId] = null;
            }
            else
            {
                if (!kernel.Declare(contract)) throw new ArgumentException("Notification declaration rejected: " + contract.ActionId);
                declarations.Add(contract.ActionId, contract);
            }
            claims.Add(contract);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TryProcess(Pawn subject, NotificationContract contract)
        => Process(subject, contract, Assembly.GetCallingAssembly());

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TryProcess(Pawn subject, string actionId)
        => Process(subject, actionId, Assembly.GetCallingAssembly());

    private static bool Registered(NotificationContract contract) => contract != null
        && declarations.TryGetValue(contract.ActionId, out var registered) && ReferenceEquals(contract, registered);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TryProcess(Thing subject, NotificationContract contract)
        => Process(subject, contract, Assembly.GetCallingAssembly());

    private static bool Process(Thing subject, NotificationContract contract, Assembly caller)
    {
        if (subject == null) throw new ArgumentNullException(nameof(subject));
        return Registered(contract) && Process(subject, contract.ActionId, caller);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TryProcess(Thing subject, string actionId)
        => Process(subject, actionId, Assembly.GetCallingAssembly());

    private static bool Process(Thing subject, string actionId, Assembly caller)
    {
        if (subject == null) throw new ArgumentNullException(nameof(subject));
        return DiscoveryRuntime.Ready && DiscoveryRuntime.Admits(caller) && AuthorXml.ActionId(actionId) && DiscoveryRuntime.Kernel?.Notify(subject, actionId) == true;
    }

    // Keep untyped null calls to the original Pawn overloads unambiguous.
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TryProcessWorldObject(WorldObject subject, NotificationContract contract)
    {
        if (subject == null) throw new ArgumentNullException(nameof(subject));
        return Registered(contract) && ProcessWorldObject(subject, contract.ActionId, Assembly.GetCallingAssembly());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TryProcessWorldObject(WorldObject subject, string actionId)
        => ProcessWorldObject(subject, actionId, Assembly.GetCallingAssembly());

    private static bool ProcessWorldObject(WorldObject subject, string actionId, Assembly caller)
    {
        if (subject == null) throw new ArgumentNullException(nameof(subject));
        return DiscoveryRuntime.Ready && DiscoveryRuntime.Admits(caller) && AuthorXml.ActionId(actionId) && DiscoveryRuntime.Kernel?.Notify(subject, actionId) == true;
    }
}
