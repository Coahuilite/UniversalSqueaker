using System;
using FerriteLib.UiKit.Kernel;

namespace UniversalSqueaker.UI;

/// <summary>Optional environment for a complete settings page. Existing sources keep their native
/// environment; an isolated author supplies its own instance, never a game-world substitute.</summary>
public interface IUsSettingsHostServices
{
    UsDefinitionSnapshot Directory { get; }
    string PolicyStatus { get; }
    IUsBehaviorPageSource Behavior { get; }
    string RowDiagnostic { get; }
    bool PublicationPending { get; }
    bool CanRestoreSettings { get; }
    UsConfiguredSupply? ConfiguredSupply(UsRosterTarget? target);
    string ConfiguredPath(UsRosterTarget? target, IUiTranslation translation);
    void Confirm(string title, string message, string confirm, Action apply);
    void RetrySave();
    bool CanOpenResponseDiagnostics { get; }
    string ResponseDiagnosticsEntryStatus { get; }
    void OpenResponseDiagnostics();
}

public readonly struct UsSettingsConfirmation
{
    public UsSettingsConfirmation(string title, string message, string confirm, Action apply)
    { Title = title; Message = message; Confirm = confirm; Apply = apply; }
    public string Title { get; }
    public string Message { get; }
    public string Confirm { get; }
    public Action Apply { get; }
}
