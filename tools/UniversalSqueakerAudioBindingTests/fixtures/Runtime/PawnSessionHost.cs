using System.Collections.Generic;
using System.Linq;
using Verse;

namespace UniversalSqueaker;

// The offline pawn-only host has neither the native slot registry nor process election.
public static partial class SqueakerRuntime
{
    private sealed class PendingLifecycleOp
    {
        internal readonly Game? ReadyGame;
        internal PendingLifecycleOp(Game? readyGame) { ReadyGame = readyGame; }
    }
    private static readonly Dictionary<int, PawnResponseAdapter> sessions = new();
    private static PendingLifecycleOp? pendingLifecycle;
    private static int pendingMainThreadDrainScheduled;
    private static System.WeakReference<Game>? sessionGame;
    private static bool InCurrentGame => sessionGame == null ? Current.Game == null
        : sessionGame.TryGetTarget(out var game) && ReferenceEquals(Current.Game, game);
    private static bool worldReady;
    private static Map? releasingMap;

    internal static void WorldReady(Game game) => RequestLifecycle(game);
    public static void ResetSession() => RequestLifecycle(null);

    private static void RequestLifecycle(Game? readyGame)
    {
        // F-06: coalesce worker-thread WorldReady with ResetSession into one atomic immutable pending op
        // consumed once by whichever main-thread entry runs first (SessionFor or ExecuteWhenFinished).
        if (!UnityData.IsInMainThread)
        {
            System.Threading.Interlocked.Exchange(ref pendingLifecycle, new PendingLifecycleOp(readyGame));
            if (System.Threading.Interlocked.Exchange(ref pendingMainThreadDrainScheduled, 1) == 0)
                LongEventHandler.ExecuteWhenFinished(ApplyPendingMainThreadLifecycle);
            return;
        }
        System.Threading.Interlocked.Exchange(ref pendingLifecycle, null);
        ResetSessionOnMainThread(readyGame, readyGame != null);
    }
    private static void ApplyPendingMainThreadLifecycle()
    {
        if (!UnityData.IsInMainThread) return;
        System.Threading.Interlocked.Exchange(ref pendingMainThreadDrainScheduled, 0);
        var pending = System.Threading.Interlocked.Exchange(ref pendingLifecycle, null);
        if (pending != null) ResetSessionOnMainThread(pending.ReadyGame, pending.ReadyGame != null);
    }

    internal static void ReleaseMap(Map map)
    {
        if (UnityData.IsInMainThread) ReleaseMapOnMainThread(map);
        else LongEventHandler.ExecuteWhenFinished(() => ReleaseMapOnMainThread(map));
    }

    private static void ReleaseMapOnMainThread(Map map)
    {
        if (!UnityData.IsInMainThread) return;
        var exiting = sessions.Where(x => x.Value.OnMap(map)).ToArray();
        foreach (var pair in exiting)
        {
            sessions.Remove(pair.Key);
        }
        var previous = releasingMap;
        releasingMap = map;
        try { foreach (var pair in exiting) pair.Value.Release(); }
        finally { releasingMap = previous; }
    }
}

public sealed class ResponseSessionLifecycle : GameComponent
{
    private readonly Game game;
    public ResponseSessionLifecycle(Game game)
    {
        SqueakerRuntime.ResetSession();
        this.game = game;
        SqueakDiagnosticsOverlay.NotifyGameChanged();
    }

    public override void StartedNewGame() { SqueakerRuntime.WorldReady(game); SqueakDiagnosticsOverlay.NotifyGameChanged(); }
    public override void LoadedGame() { SqueakerRuntime.WorldReady(game); SqueakDiagnosticsOverlay.NotifyGameChanged(); }
}
