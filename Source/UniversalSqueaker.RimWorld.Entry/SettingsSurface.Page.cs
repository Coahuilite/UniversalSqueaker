using System;
using System.Collections.Generic;

namespace UniversalSqueaker;

internal interface IUsSettingsQueries : IUsRuntimeQueries
{
    IReadOnlyList<SettingsTable> FallbackTargets();
    SettingsFallback Fallback(SettingsTarget target);
}

internal interface IUsSettingsSession : IUsRuntimeSettings, IUsSettingsQueries { }

internal sealed record SettingsTable(string Key, string Label, bool Exists)
{
    internal string Source { get; init; } = "";
    internal string PackageId { get; init; } = "";
}

// Fallback files have a separate owner. null = inherit, "" = explicit silence.
internal sealed record FallbackAction(string Id, string Label, string? Own, string? Effective);
internal sealed record SettingsFallback(bool Exists, bool Maintainer, bool Editable,
    IReadOnlyList<FallbackAction> Actions, IReadOnlyList<SettingsOption> Sounds, string Status = "");
internal sealed record SetFallback(SettingsTarget Target, string Action, string? Sound) : SettingsCommand;
internal enum FallbackOperation { Create, Restore, Delete }
internal sealed record ChangeFallback(SettingsTarget Target, FallbackOperation Operation) : SettingsCommand;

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
    void Open(string root, IUsSettingsQueries queries, Func<SettingsCommand, SettingsResult> submit,
        Func<SettingsClose, string?> prepareClose, Action<SettingsPageExit, string?> finished);
    void Focus();
    void RequestClose();
}
