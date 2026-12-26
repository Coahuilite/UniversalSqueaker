using System;

namespace UniversalSqueaker;

// A UI transfer carries plain data, not a callback into a disposed provider.
// Original fixes the command address at the instant the player starts editing.
internal sealed record SettingsDraft(SettingsCommand Original, string Label, string Initial, string Text,
    string Error = "")
{
    internal bool Changed => Text != Initial;
    // A corrected or transferred field can still need an explicit decision.
    internal bool RequiresDecision { get; init; }
}

internal enum SettingsPageExit { Closed, Discarded, Transfer, Interrupted }

// The optional host owns its window, not the editor transaction. Completion with a fault
// transfers the same live session to the native editor; only the official entry may close it.
internal interface IUsSettingsPage : IDisposable
{
    SettingsDraft? Draft { get; }
    void Open(string root, IUsRuntimeQueries queries, Func<SettingsCommand, SettingsResult> submit,
        Func<SettingsClose, string?> prepareClose, Action<SettingsPageExit, string?> finished);
    void Focus();
    void RequestClose();
}
