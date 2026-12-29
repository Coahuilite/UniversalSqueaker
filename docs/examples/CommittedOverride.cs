using System.Text.Json.Nodes;
using UniversalSqueaker.Sdk;

namespace Example.Worker;

// Replace the complete Work row for a target in this product's catalog.
// Other products can use Human without inheriting this choice.
public static class QuietWorkOverride
{
    private static UsOverride Quiet(string race) => new()
    {
        Family = "Pawn", Target = race, Action = "us.core/Work",
        Values = new JsonObject { ["Volume"] = 0d }
    };

    // A committed change may still need publication. The update pump repairs
    // that publication without writing the document again.
    public static bool TryCommit(string ownedRace, out string diagnostic)
    {
        diagnostic = "SettingsAuthorityUnavailable";
        return WorkerMod.Voices is { } settings && settings.CommitOverride(Quiet(ownedRace), out diagnostic);
    }

    // A queued edit is visible immediately and saved after the debounce interval.
    public static bool TryQueue(string ownedRace, out string diagnostic)
    {
        diagnostic = "SettingsAuthorityUnavailable";
        return WorkerMod.Voices is { } settings && settings.QueueOverride(Quiet(ownedRace), out diagnostic);
    }
}
