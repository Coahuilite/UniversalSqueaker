using System;
using System.Collections.Generic;
using System.Linq;
using FerriteLib.UiKit.Kernel;

namespace UniversalSqueaker.UI;

/// <summary>Bounded option browsing inside the pack query. Query text never adopts an option.</summary>
internal static class UsPackQueryControls
{
    private const float Gap = 4f;
    private static string LabelKey(string id) => id == "race" ? "US.Packs.Filter.Race"
        : id == "xeno" ? "US.Packs.Filter.Xenotype" : "US.Packs.Filter.Author";
    private static string ValueKey(string id) => id == "race" ? "race-filter" : id == "xeno" ? "xenotype-filter" : "pack-filter";
    private static string OptionsKey(string id) => id == "race" ? "race-filter-options" : id == "xeno" ? "xenotype-filter-options" : "author-options";
    internal static UsBrowseListState State(UiWidgetContext ctx, string id) => ctx.Bindings.Get<UsBrowseListState>("pack-" + id + "-state");
    internal static IReadOnlyList<FilterOptionView> Rows(UiWidgetContext ctx, string id, out int page, out int pages, out int count)
    {
        var state = State(ctx, id);
        var matches = ctx.Bindings.GetOptions<FilterOptionView>(OptionsKey(id))
            .Where(x => UsBrowseListView.Contains(x.DisplayName, state.Query) || UsBrowseListView.Contains(x.Value, state.Query)).ToArray();
        count = matches.Length;
        return UsBrowseListView.Slice(matches, state.Page, 8, out page, out pages);
    }
    private static float Band(UiWidgetContext ctx, string text, float width)
        => UsKernelDraw.TextBandHeight(Math.Max(1, width - 16), ctx, text, UiFont.Small, 28) + Gap;
    internal static string Caption(UiWidgetContext ctx, string id)
    {
        string value = ctx.Bindings.Get<string>(ValueKey(id)) ?? "";
        string label = value == "" ? UsKernelDraw.Keyed(ctx, "US.Packs.Filter.All")
            : ctx.Bindings.GetOptions<FilterOptionView>(OptionsKey(id)).FirstOrDefault(x => x.Value == value).DisplayName ?? value;
        return UsKernelDraw.Keyed(ctx, LabelKey(id)) + ": " + label;
    }
    internal static void Validate(IUiBindingAccess bindings, string path)
    {
        foreach (string id in new[] { "race", "xeno", "author" })
            Validate(bindings, path, id);
    }
    internal static void Validate(IUiBindingAccess bindings, string path, string id)
    {
        bindings.ValidateValue<UsBrowseListState>("pack-" + id + "-state", path);
        bindings.ValidateValue<string>("pack-" + id + "-query", path);
        bindings.ValidateAction<string>("pack-" + id + "-options", path);
        bindings.ValidateOptions<FilterOptionView>(OptionsKey(id), path);
    }
    internal static float Height(UiWidgetContext ctx, float width)
    {
        float height = 0;
        foreach (string id in new[] { "race", "xeno", "author" })
        {
            height += Band(ctx, Caption(ctx, id), width - 84);
            if (!State(ctx, id).SourcesOpen) continue;
            var rows = Rows(ctx, id, out _, out _, out _);
            height += 64;
            foreach (var row in rows) height += Band(ctx, row.DisplayName, width);
            if (rows.Count == 0) height += Band(ctx, UsKernelDraw.Keyed(ctx, "US.Browse.NoMatches"), width);
        }
        return height;
    }
    internal static void Draw(float x, float y, float width, UiWidgetContext ctx)
    {
        foreach (string id in new[] { "race", "xeno", "author" })
        {
            var state = State(ctx, id);
            void Command(string op) => ctx.Bindings.Invoke("pack-" + id + "-options", op);
            float height = Band(ctx, Caption(ctx, id), width - 84);
            UsKernelDraw.HelpHover(new UiLayoutRect(x, y, width, height - Gap), ctx,
                id == "race" ? "us/filter-bar/race" : id == "xeno" ? "us/filter-bar/xenotype" : "us/filter-bar/author");
            if (UsKernelDraw.SelectionButton(new UiLayoutRect(x, y, Math.Max(1, width - 84), height - Gap), ctx,
                Caption(ctx, id), ctx.Theme, state.SourcesOpen, controlId: "pack-" + id + "-open")) Command("toggle");
            if (UsKernelDraw.SelectionButton(new UiLayoutRect(x + width - 80, y, 80, height - Gap), ctx,
                UsKernelDraw.Keyed(ctx, "US.Browse.Clear"), ctx.Theme, false, controlId: "pack-" + id + "-clear"))
                ctx.Bindings.Set(ValueKey(id), "");
            y += height;
            if (!state.SourcesOpen) continue;
            UsKernelDraw.LiveTextField(new UiLayoutRect(x, y, Math.Max(1, width - 84), 28), ctx, "pack-" + id + "-query");
            if (UsKernelDraw.SelectionButton(new UiLayoutRect(x + width - 80, y, 80, 28), ctx,
                UsKernelDraw.Keyed(ctx, "US.Browse.ClearSearch"), ctx.Theme, false, controlId: "pack-" + id + "-query-clear")) Command("clear");
            y += 32;
            var rows = Rows(ctx, id, out int page, out int pages, out int count);
            foreach (var row in rows)
            {
                height = Band(ctx, row.DisplayName, width);
                if (UsKernelDraw.SelectionButton(new UiLayoutRect(x, y, width, height - Gap), ctx, row.DisplayName, ctx.Theme,
                    ctx.Bindings.Get<string>(ValueKey(id)) == row.Value, controlId: "pack-" + id + "-option", itemKey: row.Value))
                {
                    ctx.Bindings.Set(ValueKey(id), row.Value);
                    Command("close");
                }
                y += height;
            }
            if (rows.Count == 0)
            {
                string empty = UsKernelDraw.Keyed(ctx, "US.Browse.NoMatches");
                height = Band(ctx, empty, width);
                UsKernelDraw.Label(new UiLayoutRect(x, y, width, height - Gap), empty, ctx, UiFont.Small);
                y += height;
            }
            if (UsKernelDraw.SelectionButton(new UiLayoutRect(x, y, 60, 28), ctx, "‹", ctx.Theme, false, controlId: "pack-" + id + "-prev")) Command("prev");
            string summary = string.Format(UsKernelDraw.Keyed(ctx, "US.Browse.OptionsCount"), count, page + 1, pages);
            UsKernelDraw.Label(new UiLayoutRect(x + 64, y, Math.Max(1, width - 128), 28), summary, ctx, UiFont.Small);
            if (UsKernelDraw.SelectionButton(new UiLayoutRect(x + width - 60, y, 60, 28), ctx, "›", ctx.Theme, false, controlId: "pack-" + id + "-next")) Command("next");
            y += 32;
        }
    }
}

/// <summary>The roster's independent, bounded author chooser. Only an actual candidate selection
/// writes the complete author token; the query and pager stay in the existing browse owner.</summary>
public sealed class UsRosterAuthorWidget : IUiWidget
{
    public const string KindName = "us/roster-author";
    private const float Gap = 4f;
    private bool summaryOnly;
    public string Kind => KindName;
    public static void Register() => UiWidgetRegistry.Define(new UiWidgetDefinition(UsKernelWidgetRegistrar.Scope,
        KindName, () => new UsRosterAuthorWidget(), new UiAttributeSchema(new UiAttributeDefinition("Id"),
            new UiAttributeDefinition("Kind"), new UiAttributeDefinition("SummaryOnly", UiAttributeKind.Boolean))));
    public void Configure(UiElementSpec spec) => summaryOnly = spec.TryGetBoolean("SummaryOnly", out bool only) && only;
    public void Validate(IUiBindingAccess bindings, string path)
    {
        bindings.ValidateValue<string>("pack-filter", path);
        UsPackQueryControls.Validate(bindings, path, "author");
    }

    private static float DisplayCap()
    {
#if US_FULL_PREVIEW
        // A neutral author preview has no physical game screen. The policy ceiling bounds the
        // display, and the shared popup further clamps to the actual author viewport.
        return WindowChromeLayout.SettingsWidthCeiling * .5f;
#else
        return Math.Max(UsFilterBarWidget.MinOptionDisplayWidth,
            WindowChromeLayout.SettingsWindowWidth(Verse.UI.screenWidth, Verse.UI.screenHeight) * .5f);
#endif
    }

    private static string CountCaption(UiWidgetContext ctx, int count, int page, int pages)
        => string.Format(UsKernelDraw.Keyed(ctx, "US.Browse.OptionsCount"), count, page + 1, pages);

    private static float PagerHeight(UiWidgetContext ctx, float width, float height, string caption)
        => UsKernelDraw.TextBandHeight(Math.Max(1, width - 104), UsKernelDraw.Text(ctx), caption, height);

    public float Measure(UiWidgetContext ctx)
    {
        float h = UsKernelDraw.ControlHeight(ctx, 30);
        if (summaryOnly || !UsPackQueryControls.State(ctx, "author").SourcesOpen) return h;
        UsPackQueryControls.Rows(ctx, "author", out int page, out int pages, out int count);
        return 3 * (h + Gap) + PagerHeight(ctx, ctx.ViewWidth, h, CountCaption(ctx, count, page, pages));
    }

    public void Draw(UiLayoutRect rect, UiWidgetContext ctx)
    {
        float h = UsKernelDraw.ControlHeight(ctx, 30), x = rect.X, y = rect.Y, width = rect.Width;
        string caption = UsPackQueryControls.Caption(ctx, "author");
        UsKernelDraw.HelpHover(rect, ctx, "us/filter-bar/author");
        if (summaryOnly)
        {
            var text = UsKernelDraw.TextForDrawing(ctx);
            UsKernelDraw.StyledLabel(ctx, rect, UsKernelDraw.Ellipsized(caption, text, width), singleLine: true);
            return;
        }

        var state = UsPackQueryControls.State(ctx, "author");
        bool expanded = state.SourcesOpen;
        void Command(string op) => ctx.Bindings.Invoke("pack-author-options", op);
        bool Button(float bx, float by, float bw, float bh, string label, string id, bool selected = false)
            => UsKernelDraw.StyledButton(new UiLayoutRect(bx, by, Math.Max(1, bw), bh), ctx, label, selected, controlId: id);
        if (Button(x, y, width - 84, h, caption, "pack-author-open", expanded)) Command("toggle");
        if (Button(x + width - 80, y, 80, h, UsKernelDraw.Keyed(ctx, "US.Browse.Clear"), "pack-author-clear")
            && ctx.Bindings.Get<string>("pack-filter") != "") ctx.Bindings.Set("pack-filter", "");
        if (!expanded) return;

        y += h + Gap;
        const float searchLabel = 58;
        UsKernelDraw.StyledLabel(ctx, new UiLayoutRect(x, y, searchLabel, h), UsKernelDraw.Keyed(ctx, "US.B.AuthorSearch"), singleLine: true);
        UsKernelDraw.LiveTextField(new UiLayoutRect(x + searchLabel + Gap, y, Math.Max(1, width - searchLabel - 88), h), ctx, "pack-author-query");
        if (Button(x + width - 80, y, 80, h, UsKernelDraw.Keyed(ctx, "US.Browse.ClearSearch"), "pack-author-query-clear")) Command("clear");

        y += h + Gap;
        var rows = UsPackQueryControls.Rows(ctx, "author", out int page, out int pages, out int count);
        float labelWidth = Math.Min(120, width * .42f);
        var labelRun = UsKernelDraw.TextForDrawing(ctx);
        string candidateLabel = UsKernelDraw.Keyed(ctx, "US.B.AuthorCandidates");
        UsKernelDraw.StyledLabel(ctx, new UiLayoutRect(x, y, labelWidth, h),
            UsKernelDraw.Ellipsized(candidateLabel, labelRun, labelWidth), singleLine: true);
        var candidate = new UiLayoutRect(x + labelWidth + Gap, y, Math.Max(1, Math.Min(220, width - labelWidth - Gap)), h);
        if (rows.Count > 0)
        {
            // F5: cap DISPLAY only before the shared content-driven popup sizing. Do not use
            // truncated labels, filtered indexes or the query itself as selection identities.
            float cap = DisplayCap();
            var choices = rows.Select(row => new KeyValuePair<string, string>(
                UsKernelDraw.Ellipsized(row.DisplayName, ctx, UiFont.Small, cap), row.Value)).ToArray();
            UsKernelDraw.Dropdown(candidate, "pack-author-candidate", ctx, ctx.Bindings.Get<string>("pack-filter"), choices,
                selected => { ctx.Bindings.Set("pack-filter", selected); Command("close"); });
        }
        else
            UsKernelDraw.StyledLabel(ctx, candidate, UsKernelDraw.Ellipsized(UsKernelDraw.Keyed(ctx, "US.Browse.NoMatches"), labelRun, candidate.Width), singleLine: true);

        y += h + Gap;
        string countCaption = CountCaption(ctx, count, page, pages);
        float pagerHeight = PagerHeight(ctx, width, h, countCaption);
        if (Button(x, y, 48, pagerHeight, "‹", "pack-author-prev")) Command("prev");
        UsKernelDraw.StyledLabel(ctx, new UiLayoutRect(x + 52, y, Math.Max(1, width - 104), pagerHeight), countCaption);
        if (Button(x + width - 48, y, 48, pagerHeight, "›", "pack-author-next")) Command("next");
    }
}
