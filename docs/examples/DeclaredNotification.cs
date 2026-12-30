using System.Runtime.CompilerServices;
using UniversalSqueaker;
using UniversalSqueaker.Authoring;
using Verse;

namespace Example.Worker;

// Call Register once in the owning Mod constructor, just after a successful UsHost.Attach.
// This single C# declaration replaces the old unregistered-string notification prerequisite.
public static class FinishedNotification
{
    public static readonly NotificationContract Contract = new("example.worker/Finished", intervalTicks: 120);
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Register() => SqueakerNotifications.Declare(Contract);
    // True means input processed, even when qualification/audio/output prevents playback.
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TryProcessWorkFinished(Pawn actualWorker) => SqueakerNotifications.TryProcess(actualWorker, Contract);
}
