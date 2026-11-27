using System;
using FerriteLib.UiKit.Kernel;

namespace UniversalSqueaker.UI;

public static partial class UsKernelSettingsHost
{
    private static UsDefinitionSnapshot Directory(IUsKernelSettingsSource source)
    {
        if (source is IUsSettingsHostServices services) return services.Directory;
#if US_PREVIEW_NEUTRAL
        throw new InvalidOperationException("The isolated complete page needs an explicit author environment.");
#else
        return RaceDefinitionCatalog.Current;
#endif
    }
    private static string PolicyStatus(IUsKernelSettingsSource source)
    {
        if (source is IUsSettingsHostServices services) return services.PolicyStatus;
#if US_PREVIEW_NEUTRAL
        throw new InvalidOperationException("The isolated complete page needs an explicit author environment.");
#else
        return SqueakerRuntime.PolicyStatus;
#endif
    }
    private static IUsBehaviorPageSource Behavior(IUsKernelSettingsSource source)
    {
        if (source is IUsSettingsHostServices services) return services.Behavior;
#if US_PREVIEW_NEUTRAL
        throw new InvalidOperationException("The isolated complete page needs its original behavior owner.");
#else
        return new UsSettingsBehaviorPageSource(source);
#endif
    }
    private static void Confirm(IUsKernelSettingsSource source, string title, string message, string confirm, Action apply)
    {
        if (source is IUsSettingsHostServices services) services.Confirm(title, message, confirm, apply);
#if US_PREVIEW_NEUTRAL
        else throw new NotSupportedException("This author environment has no confirmation window.");
#else
        else UsConfirmWindow.Open(title, message, confirm, apply);
#endif
    }
    private static string RowDiagnostic(IUsKernelSettingsSource source)
    {
        if (source is IUsSettingsHostServices services) return services.RowDiagnostic;
#if !US_FULL_PREVIEW
        return (source as UsKernelSettingsSource)?.RowDiagnostic ?? "";
#else
        return "";
#endif
    }
    private static void RetrySave(IUsKernelSettingsSource source)
    {
        if (source is IUsSettingsHostServices services) services.RetrySave();
#if !US_PREVIEW_NEUTRAL
        else SqueakerMod.Instance?.RetrySettingsSave();
#endif
    }

#if US_FULL_PREVIEW
    /// <summary>The complete production PAGE, not a window shell. Uses the original manifest,
    /// registry, bindings, navigation and preparation. The caller owns the single Host lifetime.</summary>
    public static UiHost CreateIsolatedSettingsPage(IUsKernelSettingsSource source, ITextMetrics metrics,
        IUiTranslation translation, UiLayoutManifest? definition = null)
        => CreateIsolatedSettingsPage(source, metrics, translation, definition, retainBehaviorDisplay: false);

    // Only the built-in full-window provider opts in to the known behavior region. Independent
    // author roots, custom sources and externally edited definitions retain their full original path.
    internal static UiHost CreateIsolatedSettingsPage(IUsKernelSettingsSource source, ITextMetrics metrics,
        IUiTranslation translation, UiLayoutManifest? definition, bool retainBehaviorDisplay)
    {
        if (source is not IUsSettingsHostServices) throw new ArgumentException("Supply an isolated author environment.", nameof(source));
        UsKernelWidgetRegistrar.EnsureRegistered();
        var bumper = new SessionRevisionBumper();
        var writes = BuildBindings(source, bumper, translation, null, metrics, retainBehaviorDisplay);
        var host = new UiHost(Source, definition ?? PageDefinition(source.ViewState.WideLayout, rosterWide: source.ViewState.RosterIsWide), writes.Bindings, UsTheme.Surface(), metrics, translation);
        try
        {
            bumper.Attach(host);
            host.Session.HelpGracePasses = 0;
            if (writes.BehaviorDisplay is UsBehaviorDisplayCapture display)
                UiRetainedRegions.Attach(host, "b-actions", display.CaptureCurrent, display.Reads);
            return host;
        }
        catch { host.Dispose(); throw; }
    }
#endif
}
