using System;
using System.IO;
using FerriteLib.UiKit.Kernel;
using UniversalSqueaker.UI;

namespace UniversalSqueaker.Preview;

/// <summary>The complete production settings PAGE. The optional window entry composes this exact
/// page factory/document transaction with the formal window shell; the existing entry stays page-only.</summary>
public static class UsSettingsPreviewProvider
{
    public const string PreviewId = "coahuilite.universalsqueaker/settings-page";
    public const string LayoutDocumentId = "us.settings.author";
    public const string StyleDocumentId = "us.settings.styles";
    public const string LayoutFileName = "Layout.Schema2.xml";
    public const string StyleFileName = "Styles.xml";
    public static UiPreviewRegistration Register(ITextMetrics metrics, IUiTranslation translation, string measurementSource)
        => Register(new UiPreviewContext(metrics, translation, measurementSource));
    public static UiPreviewRegistration Register(UiPreviewContext context)
        => CreateRegistration(context, window: false);
#if US_WINDOW_PREVIEW
    internal static UiPreviewRegistration RegisterWindow(UiPreviewContext context)
        => CreateRegistration(context, window: true);
#endif
    private static UiPreviewRegistration CreateRegistration(UiPreviewContext context, bool window)
    {
        if (context == null) throw new ArgumentNullException(nameof(context));
        if (FerriteLibVersion.Api < new Version(0, 9, 0) || FerriteLibVersion.Api >= new Version(0, 10, 0))
            throw new InvalidOperationException("Select one compatible FL0.9 carrier.");
        if (context.Watch && context.AuthorDirectory == null)
            throw new ArgumentException("Watch requires an explicit author directory.", nameof(context));
        string language = context.Language == "en" ? "English" : context.Language == "zh-Hans" ? "ChineseSimplified" : context.Language;
        var translation = new UsBehaviorPreviewProvider.KeyedTranslation(language, context.Translation);
        string id = PreviewId, name = translation.Translate("US.SettingsCategory");
        UiPreviewKind kind = UiPreviewKind.Settings;
#if US_WINDOW_PREVIEW
        if (window)
        {
            id = UsSettingsWindowPreviewProvider.PreviewId;
            name = UsSettingsWindowPresentation.Title(name, translation);
            kind = UiPreviewKind.Window;
        }
#endif
        return new UiPreviewRegistration(id, name, kind, () =>
        {
            UiHost? host = null;
            UiDocumentService? documents = null;
#if US_WINDOW_PREVIEW
            UiWindowShell? shell = null;
#endif
            try
            {
                string full = UsKernelSettingsHost.ReadBehaviorAuthorDocument();
                var layout = UiLayoutManifest.Parse(full);
                string? styleId = null;
                if (context.AuthorDirectory != null)
                {
                    documents = new UiDocumentService(autoWatch: context.Watch);
                    documents.AddProjectedLayout(new UiDocumentSource(LayoutDocumentId, UiDocumentKind.Layout,
                        Path.Combine(context.AuthorDirectory, LayoutFileName)), full, UiLayoutManifest.Parse);
                    layout = documents.GetSnapshot(LayoutDocumentId)?.Layout
                        ?? throw new InvalidOperationException("No valid US author layout.");
                    string styles = Path.Combine(context.AuthorDirectory, StyleFileName);
                    if (File.Exists(styles))
                    {
                        documents.Add(new UiDocumentSource(StyleDocumentId, UiDocumentKind.Style, styles));
                        if (documents.GetSnapshot(StyleDocumentId)?.HasLastGood != true)
                            throw new InvalidOperationException("No valid standalone US styles.");
                        styleId = StyleDocumentId;
                    }
                }
                var data = new UsSettingsPreviewSource(translation, requireNativeConfirmation: window);
                host = UsKernelSettingsHost.CreateIsolatedSettingsPage(data, context.Metrics, translation, layout,
                    retainBehaviorDisplay: window && context.AuthorDirectory == null);
                if (!window) data.Attach(host);
                if (documents != null && !documents.Attach(host, LayoutDocumentId, styleId))
                    throw new InvalidOperationException("US author document transaction could not attach.");
                var current = host;
                string sample = UsSettingsPreviewSource.Identity + "; language=" + language;
                string stylesSource = styleId == null ? "layout-inline" : "Styles.xml overrides inline";
#if US_WINDOW_PREVIEW
                if (window)
                {
                    shell = new UsSettingsPreviewWindowShell(context.Metrics, translation, data);
                    return new UiPreviewInstance(host, sample + "; formal-window=GameSettingsWindow/UiWindowShell-v1; native-save/diagnostics/remix-confirmation=Unsupported; styles=" + stylesSource,
                        context.MeasurementSource, documents, size => UsKernelSettingsHost.PreparePage(current, size), documents, shell);
                }
#endif
                return new UiPreviewInstance(host, sample + "; page-only; shell=not-adopted; styles=" + stylesSource,
                    context.MeasurementSource, documents, size => UsKernelSettingsHost.PreparePage(current, size), documents);
            }
            catch
            {
                try
                {
#if US_WINDOW_PREVIEW
                    shell?.Dispose();
#endif
                    host?.Dispose();
                }
                finally { documents?.Dispose(); }
                throw;
            }
        });
    }
}
