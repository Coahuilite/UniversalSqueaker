using System;
#if !US_FULL_PREVIEW
using UnityEngine;
#endif

using FerriteLib.UiKit.Kernel;

namespace UniversalSqueaker.UI;

/// <summary>
/// Base for kernel-owned US section composites. It owns the three shared behaviors of every
/// settings section:
///  - Tab visibility: a <c>Tab</c> attribute (Basic/Tuning/Packs) hides the section (Measure = 0 and
///    no Draw) unless it matches the session <c>UiBindings.ActiveTabBind</c> value binding;
///  - card frame + title from <c>TitleKey</c>/<c>Title</c> + help-selection accent border;
///  - session-level fallback: Measure/Draw exceptions trip the session slot and draw a stable
///    fallback instead of corrupting the frame.
/// </summary>
public abstract class UsSectionWidgetBase : IUiWidget
{
    private UiElementSpec spec = UiElementSpec.Empty;

    /// <summary>Keyed format string of the tripped-section caption; <c>{0}</c> is the card title.</summary>
    private const string FallbackNoteKey = "US.Card.FallbackNote";

    string IUiWidget.Kind => Kind;

    public abstract string Kind { get; }

    public void Configure(UiElementSpec spec)
    {
        this.spec = spec ?? throw new ArgumentNullException(nameof(spec));
    }

    public abstract void Validate(IUiBindingAccess bindings, string elementPath);

    public float Measure(UiWidgetContext ctx)
    {
        if (!IsVisible(ctx)) return 0f;
        return UiSessionGuard.MeasureOrFallback(
            ctx,
            spec.Id,
            Kind,
            ctx.ElementPath,
            TitleHidden ? Math.Max(0f, FallbackHeight(ctx)) : UsCardLayout.MeasureBody(FallbackHeight(ctx), titleHidden: false),
            () => TitleHidden ? Math.Max(0f, MeasureBody(ctx)) : CardHeight(ctx, MeasureBody(ctx)));
    }

    public void Draw(UiLayoutRect rect, UiWidgetContext ctx)
    {
        if (rect.Width <= 1f || rect.Height <= 1f) return;
        if (!IsVisible(ctx)) return;

        string elementId = spec.Id;
        UiSessionGuard.DrawOrFallback(
            ctx,
            elementId,
            Kind,
            ctx.ElementPath,
            rect,
            () => DrawBody(rect, ctx),
            fallback => DrawFallback(fallback, ctx));
    }

    /// <summary>
    /// True when a declarative container already provides the card chrome (S3/S5 step A). The measure then
    /// drops the card math and the body width stops subtracting the card's side padding, because the
    /// container's own Padding already inset the rect this widget was arranged in.
    /// </summary>
    protected bool TitleHidden
    {
        get
        {
            if (!spec.TryGetAttribute("TitleHidden", out string raw)) return false;
            string value = raw.Trim();
            return string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "1", StringComparison.Ordinal);
        }
    }

    /// <summary>True when the section's Tab attribute (if any) matches the active-tab binding.</summary>
    protected bool IsVisible(UiWidgetContext ctx)
    {
        if (!spec.TryGetAttribute("Tab", out string tab) || tab.Trim().Length == 0) return true;
        string active = ctx.Bindings.TryGet(UiBindings.ActiveTabBind, out string current) ? current : "";
        return string.Equals(tab.Trim(), active, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The one card-title outlet: a non-empty <c>TitleKey</c> attribute resolves through the Host
    /// translation seam, otherwise the literal <c>Title</c> attribute is used, otherwise the widget
    /// Kind. Measure and Draw both take the title from here, so a section never sizes one string and
    /// draws another.
    /// </summary>
    protected string SectionTitle(UiWidgetContext ctx)
    {
        if (spec.TryGetAttribute("TitleKey", out string key) && key.Trim().Length > 0)
        {
            return ctx.Translation.Translate(key.Trim());
        }

        return spec.TryGetAttribute("Title", out string title) ? title : Kind;
    }

    /// <summary>
    /// Caption drawn instead of the body once the session guard has tripped this section. The title is
    /// injected into the keyed format string instead of concatenated, so a language that puts the note
    /// before the title may do so; the title itself still comes from <see cref="SectionTitle"/>, the
    /// single title outlet.
    /// </summary>
    private string FallbackNote(UiWidgetContext ctx)
    {
        return string.Format(UsKernelDraw.Keyed(ctx, FallbackNoteKey), SectionTitle(ctx));
    }

    /// <summary>
    /// Whether the help panel is currently explaining this section (drives the accent border).
    /// After the D2 ruling retired pinned selection, the border follows the live hover claim: a
    /// card gets the border while a claim resolving to one of its entries is held, so "what the
    /// panel is talking about" stays visible on the content column too. Since FL P3 the claim is
    /// session state (claimed by <see cref="UsKernelDraw.HelpHover"/>), not a binding; the
    /// <c>"&lt;section&gt;/..."</c> key prefix and this StartsWith rule are unchanged.
    /// </summary>
    protected bool IsHelpSelected(UiWidgetContext ctx)
    {
        if (!spec.TryGetAttribute("HelpRef", out string helpKey) || helpKey.Trim().Length == 0) return false;
        string hover = ctx.Session.CurrentHelpRef ?? "";
        string section = helpKey.Trim();
        // Two accepted shapes, and the second one is new with the engine-wide HelpRef contract: a control
        // inside the card claims a SUB-key ("us/pack-cards/row"), while the card's own widget can now be
        // claimed by the engine with the BARE key when the pointer is over the card and no inner element
        // claims first. StartsWith alone would leave the border dark for the bare case, which is the one the
        // engine produces for the section itself.
        return hover.Length > 0
            && (hover.StartsWith(section + "/", StringComparison.Ordinal)
                || string.Equals(hover, section, StringComparison.Ordinal));
    }

    /// <summary>Fallback body height used when Measure throws.</summary>
    protected virtual float FallbackHeight(UiWidgetContext ctx)
    {
        return 64f;
    }

    /// <summary>
    /// Width of the card body that <see cref="DrawCard"/> hands to the content callback. Measure
    /// must use this same width (ViewWidth minus card side padding) so narrow-layout branches and
    /// text-wrap heights match between Measure and Draw.
    /// </summary>
    protected float BodyWidth(UiWidgetContext ctx)
    {
        return TitleHidden ? Math.Max(1f, ctx.ViewWidth) : Math.Max(1f, ctx.ViewWidth - UsCardLayout.Padding * 2f);
    }

    /// <summary>Includes the same card chrome that DrawCard consumes.</summary>
    private float HeaderHeight(UiWidgetContext ctx) => Math.Max(UsCardLayout.HeaderHeight,
        UsKernelDraw.Text(ctx).MeasureText(SectionTitle(ctx), BodyWidth(ctx)) + 4);

    private float CardHeight(UiWidgetContext ctx, float bodyHeight)
    {
        return UsCardLayout.Padding * 2 + HeaderHeight(ctx) + UsCardLayout.HeaderGap + Math.Max(0, bodyHeight);
    }

    /// <summary>
    /// Measures the natural body height (card frame excluded) for the current context. Returns 0
    /// for sections whose dynamic content is empty.
    /// </summary>
    protected abstract float MeasureBody(UiWidgetContext ctx);

    /// <summary>Draws the section card; exceptions here are caught by the session guard.</summary>
    protected abstract void DrawBody(UiLayoutRect rect, UiWidgetContext ctx);

    /// <summary>Draws the card frame around a body draw callback (title + help border).</summary>
    protected void DrawCard(UiLayoutRect rect, UiWidgetContext ctx, Action<UiLayoutRect> drawBody)
        => DrawCard(rect, ctx, drawBody, recovering: false);

    // The guard invokes recovery directly from its catch. Neither chrome nor text may ask the
    // failed ruler again (including through font resolution or fit auditing). Keep the original
    // fixed chrome and preset drawing port here; normal cards retain paired numeric text.
    private void DrawFallback(UiLayoutRect rect, UiWidgetContext ctx)
        => DrawCard(rect, ctx, body => ctx.Drawing.Text(body, FallbackNote(ctx), UiFont.Tiny,
            ctx.Theme.Styles.Resolve(UiStatusTone.Neutral, UiEmphasis.Muted, writable: !ctx.IsDisabled).Text,
            UiTextAnchor.MiddleLeft, true), recovering: true);

    private void DrawCard(UiLayoutRect rect, UiWidgetContext ctx, Action<UiLayoutRect> drawBody, bool recovering)
    {
        UsKernelDraw.DrawHelpFocusBorder(ctx.Drawing, rect, ctx.Theme, IsHelpSelected(ctx));
        if (TitleHidden) { drawBody(rect); return; }
        float header = recovering ? UsCardLayout.HeaderHeight : HeaderHeight(ctx);
        UiThemeDraw.Panel(ctx.Drawing, rect, ctx.Theme);
        UiLayoutRect titleRect = new(rect.X + UsCardLayout.Padding, rect.Y + 2,
            Math.Max(1, rect.Width - UsCardLayout.Padding * 2), header - 4);
        if (recovering)
            ctx.Drawing.Text(titleRect, SectionTitle(ctx), UiFont.Small,
                ctx.Theme.Styles.Resolve(UiStatusTone.Neutral, writable: !ctx.IsDisabled).Text,
                UiTextAnchor.MiddleLeft, true);
        else
            UsKernelDraw.StyledLabel(ctx, titleRect, SectionTitle(ctx));
        UiThemeDraw.Solid(ctx.Drawing, new UiLayoutRect(rect.X + UsCardLayout.Padding, rect.Y + header - 2,
            Math.Max(1, rect.Width - UsCardLayout.Padding * 2), 1), ctx.Theme[UiPaletteRole.Divider]);
        UiLayoutRect bodyRect = new(rect.X + UsCardLayout.Padding, rect.Y + header + UsCardLayout.HeaderGap,
            Math.Max(1, rect.Width - UsCardLayout.Padding * 2), Math.Max(1, rect.Height - header - UsCardLayout.HeaderGap - UsCardLayout.Padding * 2));
        drawBody(bodyRect);
    }
}
