using System.Reflection;
using System.Runtime.CompilerServices;
using System;
using RimWorld.Planet;
using UniversalSqueaker.Authoring;
using Verse;

namespace UniversalSqueaker;

// Only the elected Framework implements this native port.
internal interface INativeKernel
{
    void Spawn(ThingComp comp);
    void Destroy(ThingComp comp, Map map);
    void Tick(ThingComp comp);
    bool Declare(Assembly caller, NotificationContract contract);
    bool Notify(Assembly caller, Thing subject, string action, NotificationContract? original);
    bool Notify(Assembly caller, WorldObject subject, string action, NotificationContract? original);
}

internal static class DiscoveryRuntime
{
    // Installed by the elected host before attaching any client or collecting definitions.
    internal static Func<string, bool>? AcceptsPackage = null;
    internal static Func<Assembly, bool>? AcceptsCaller = null;
    internal static bool Admits(Assembly caller) => AcceptsCaller?.Invoke(caller) == true;
    internal static INativeKernel? Kernel { get; set; }
    internal static bool Ready { get; set; }
    internal static string Failure { get; set; } = "KernelNotReady";
    internal static Action<int, string>? LogEmit { get; set; }
}

/// <summary>Existing author entry. A processed input still does not promise playback.</summary>
public static class SqueakerNotifications
{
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
        var caller = Assembly.GetCallingAssembly();
        if (!DiscoveryRuntime.Admits(caller))
            throw new InvalidOperationException("US caller unavailable");
        var kernel = DiscoveryRuntime.Kernel ?? throw new InvalidOperationException("US Kernel unavailable");
        if (!kernel.Declare(caller, contract)) throw new ArgumentException("Notification declaration rejected: " + contract.ActionId);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TryProcess(Pawn subject, NotificationContract contract)
        => Process(subject, contract?.ActionId, contract, Assembly.GetCallingAssembly());

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TryProcess(Pawn subject, string actionId)
        => Process(subject, actionId, null, Assembly.GetCallingAssembly());

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TryProcess(Thing subject, NotificationContract contract)
        => Process(subject, contract?.ActionId, contract, Assembly.GetCallingAssembly());

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TryProcess(Thing subject, string actionId)
        => Process(subject, actionId, null, Assembly.GetCallingAssembly());

    private static bool Process(Thing subject, string? actionId, NotificationContract? original, Assembly caller)
    {
        if (subject == null) throw new ArgumentNullException(nameof(subject));
        return DiscoveryRuntime.Ready && actionId != null
            && DiscoveryRuntime.Kernel?.Notify(caller, subject, actionId, original) == true;
    }

    // Keep untyped null calls to the original Pawn overloads unambiguous.
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TryProcessWorldObject(WorldObject subject, NotificationContract contract)
        => ProcessWorldObject(subject, contract?.ActionId, contract, Assembly.GetCallingAssembly());

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TryProcessWorldObject(WorldObject subject, string actionId)
        => ProcessWorldObject(subject, actionId, null, Assembly.GetCallingAssembly());

    private static bool ProcessWorldObject(WorldObject subject, string? actionId, NotificationContract? original, Assembly caller)
    {
        if (subject == null) throw new ArgumentNullException(nameof(subject));
        return DiscoveryRuntime.Ready && actionId != null
            && DiscoveryRuntime.Kernel?.Notify(caller, subject, actionId, original) == true;
    }
}
