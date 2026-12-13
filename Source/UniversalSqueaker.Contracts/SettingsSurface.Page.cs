using System;

namespace UniversalSqueaker;

// The optional host owns its window, not the editor transaction. Completion with a fault
// transfers the same live session to the native editor; only Standalone may close it.
internal interface IUsSettingsPage : IDisposable
{
    void Open(string root, IUsSettingsQueries queries, Func<SettingsCommand, SettingsResult> submit,
        Action<string?> finished);
    void Focus();
    void RequestClose();
}
