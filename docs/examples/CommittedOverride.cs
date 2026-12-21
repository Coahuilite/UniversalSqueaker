using UniversalSqueaker;

namespace Example.Worker;

// For an unmanaged host that owns the target race. Worker Voices supplies a pack for
// Human but does not own that race. Both calls replace the whole Work override row,
// so every omitted field (including Pitch) returns to inheritance.
public static class QuietWorkOverride
{
    // false: not committed; prior memory/file remain.
    // true: already committed. A Committed:RuntimePublishFailed diagnostic
    // schedules publication repair; do not retry the disk transaction as a rollback.
    public static bool TryCommit(string ownedRace, out string diagnostic)
        => SqueakerBehaviorOverrides.CommitOverride("Pawn", "", ownedRace, "", CoreActions.Work,
            new BehaviorValues { Volume = 0 }, out diagnostic) == BehaviorOverrideResult.Committed;

    // Ordinary-edit alternative: true means row accepted and saving queued, not disk Committed.
    // Run on the native owner thread; the same 0.35s save owner handles the physical write later.
    public static bool TryQueue(string ownedRace, out string diagnostic)
        => SqueakerBehaviorOverrides.QueueRaceOverride(ownedRace, CoreActions.Work,
            new BehaviorValues { Volume = 0 }, out diagnostic) == BehaviorOverrideResult.Queued;
}
