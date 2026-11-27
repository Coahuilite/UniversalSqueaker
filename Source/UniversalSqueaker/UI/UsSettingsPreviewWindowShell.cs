#if US_WINDOW_PREVIEW
using FerriteLib.UiKit.Kernel;

namespace UniversalSqueaker.UI;

/// <summary>The formal GameSettingsWindow composition on FL's same shell, with detached author
/// state in place of native save/runtime services. Execution and metrics remain host-owned.</summary>
public sealed class UsSettingsPreviewWindowShell : UiWindowShell
{
    private readonly ITextMetrics metrics;
    private readonly IUiTranslation translation;
    private readonly UsSettingsPreviewSource source;
    private readonly UiTheme chrome;
    private UiLayoutPoint lastContentSize;

    internal UsSettingsPreviewWindowShell(ITextMetrics metrics, IUiTranslation translation, UsSettingsPreviewSource source)
    {
        this.metrics = metrics;
        this.translation = translation;
        this.source = source;
        chrome = UsTheme.Surface();
        // Adoption happens in UiPreviewInstance's constructor. Subscribe before that transfer.
        HostAttached += host => { source.Attach(host); source.AttachChromeTheme(chrome); };
        HostDetached += UsSettingsWindowPresentation.AbandonRetainedDraft;
    }

    protected override ITextMetrics Metrics => metrics;
    protected override UiTheme Theme => chrome;
    protected override string Title => UsSettingsWindowPresentation.Title(translation.Translate("US.SettingsCategory"), translation);
    protected override string Subtitle => "";
    protected override float TitleBarHeight => WindowChromeLayout.TitleBarHeight;
    protected override string CloseText => UsSettingsWindowPresentation.CloseText(translation);
    protected override string ScopeIdentity => "GameSettingsWindow";

    protected override void BeforeDraw(UiLayoutRect content)
    {
        var size = new UiLayoutPoint(content.Width, content.Height);
        if (size == lastContentSize) return;
        lastContentSize = size;
        if (Host != null)
            UsSettingsWindowPresentation.ContentSizeChanged(Host, source.ViewState, size, source.SetContentLayout);
        // The one attached prepare callback uses this content box at Host's ordinary boundary.
        // There is no save tick, native audit or replacement Window sampler in this author input.
    }

    protected override void DrawNotice(UiLayoutRect rect, UiWindowNotice notice)
        => UsSettingsWindowPresentation.DrawNotice(Execution, rect, chrome, translation, notice,
            translation.Translate("US.SettingsCategory"));
}
#endif
