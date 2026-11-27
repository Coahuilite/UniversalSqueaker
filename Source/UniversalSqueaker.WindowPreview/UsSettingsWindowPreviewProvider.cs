#if US_WINDOW_PREVIEW
using FerriteLib.UiKit.Kernel;
using UniversalSqueaker.UI;

namespace UniversalSqueaker.Preview;

/// <summary>Formal GameSettingsWindow composition with one isolated production page and documents.
/// Requires the explicitly selected FL UiWindowShell v1 carrier; the old page/region entries do not.</summary>
public static class UsSettingsWindowPreviewProvider
{
    public const string PreviewId = "coahuilite.universalsqueaker/settings-window";
    /// <summary>Use the formal window's opening size in the target's logical game viewport,
    /// not the desktop window or the watching Fit/pan space.</summary>
    public static UiLayoutPoint InitialSize(UiLayoutPoint logicalViewport)
        => UsSettingsWindowPresentation.InitialSize(logicalViewport);
    public static UiPreviewRegistration Register(ITextMetrics metrics, IUiTranslation translation, string measurementSource)
        => Register(new UiPreviewContext(metrics, translation, measurementSource));
    public static UiPreviewRegistration Register(UiPreviewContext context)
        => UsSettingsPreviewProvider.RegisterWindow(context);
}
#endif
