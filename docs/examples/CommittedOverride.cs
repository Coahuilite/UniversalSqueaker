namespace Example.Worker;

// Update a native ModSettings override and publish immediately to this host's domain.
public static class QuietWorkOverride
{
    public static bool TryCommit(string ownedRace, out string diagnostic)
    {
        diagnostic = "SettingsAuthorityUnavailable";
        return ownedRace == "Human" && WorkerMod.Instance is { } mod && mod.SetWorkVolume(0d, out diagnostic);
    }

    public static bool TryQueue(string ownedRace, out string diagnostic) => TryCommit(ownedRace, out diagnostic);
}
