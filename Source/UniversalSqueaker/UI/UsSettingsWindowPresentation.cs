using System;
using FerriteLib.UiKit.Kernel;

namespace UniversalSqueaker.UI;

/// <summary>US vocabulary and content/exit policy shared by the real GameSettingsWindow and its
/// isolated composition. FL owns all shell drawing, chrome measurement and page disposal.</summary>
public static class UsSettingsWindowPresentation
{
    public static UiLayoutPoint InitialSize(UiLayoutPoint logicalScreen)
        => new(WindowChromeLayout.SettingsWindowWidth(logicalScreen.X, logicalScreen.Y),
            WindowChromeLayout.SettingsWindowHeight(logicalScreen.X, logicalScreen.Y));
    public static string Title(string category, IUiTranslation translation)
        => category + " — " + translation.Translate("US.B.Variant");
    public static string CloseText(IUiTranslation translation)
        => translation.Translate("US.Settings.Window.Close");

    public static void ContentSizeChanged(UiHost host, VoicePacksPageState state,
        UiLayoutPoint size, Action<bool> applyLayout)
    {
        // Retire coordinates, never commit or cancel the existing text draft.
        host.Session.ClosePopup();
        host.Session.Interactions.End(UiInteractionEnd.Aborted);
        if (host.Session.OwnedHotControl is UiControlKey capture) host.Session.ReleaseHotControl(capture);
        applyLayout(WindowChromeLayout.UsesWideLayout(size.X, size.Y));
        state.RosterWideLayout = WindowChromeLayout.UsesWideRoster(size.X);
        host.Invalidate();
    }

    public static void AbandonRetainedDraft(UiHost? host)
    {
        // The ordinary close policy: retained-only drafts are abandoned, not published.
        if (host?.InputState.IsEditing == true) host.TryHandleCancel();
    }

    public static void DrawNotice(IUiExecution drawing, UiLayoutRect rect, UiTheme theme,
        IUiTranslation translation, UiWindowNotice notice, string category)
    {
        UiThemeDraw.Surface(drawing, rect, theme, theme[UiPaletteRole.PanelSurface], theme[UiPaletteRole.Border]);
        var body = new UiLayoutRect(rect.X + 24f, rect.Y + 24f,
            Math.Max(0f, rect.Width - 48f), Math.Max(0f, rect.Height - 48f));
        bool prerequisite = notice == UiWindowNotice.Prerequisite;
        UiThemeDraw.Label(drawing, new UiLayoutRect(body.X, body.Y, body.Width, 30f),
            translation.Translate(prerequisite ? "US.Settings.Prerequisite.Title" : "US.Settings.PageUnavailable.Title"),
            theme, theme[UiPaletteRole.Foreground], UiFont.Medium);
        string message = translation.Translate(prerequisite ? "US.Settings.Prerequisite.Body" : "US.Settings.PageUnavailable.Body");
        if (!prerequisite) message = string.Format(message, category);
        UiThemeDraw.Label(drawing, new UiLayoutRect(body.X, body.Y + 38f, body.Width, Math.Max(1f, body.Height - 38f)),
            message, theme, theme[UiPaletteRole.SecondaryForeground], UiFont.Small);
    }
}
