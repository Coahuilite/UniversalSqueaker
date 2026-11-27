using System;
using System.IO;

using FerriteLib.UiKit.Kernel;
using Verse;

namespace UniversalSqueaker.UI;

/// <summary>
/// Production overlay Host adapter — the mod's second UiKit host, fully independent of the
/// Settings Window. It reads the real embedded Schema=2 overlay resource, resolves the
/// <c>us/camera-readout</c> kind through the shared <see cref="UiWidgetRegistry"/> (same US scope,
/// same <see cref="UsKernelWidgetRegistrar"/> as the settings host), builds the typed binding table
/// against the narrow <see cref="IUsKernelOverlaySource"/> boundary, and uses the same
/// <see cref="UsTheme"/> surface table, <see cref="VerseFerriteTextMetrics"/> metrics and
/// translation mechanism as the settings host. Any schema/kind/binding error fails here at
/// creation time; <see cref="UsKernelOverlayController"/> treats that as a permanent fallback to
/// the legacy pure-Verse readout for the game session.
/// </summary>
public static class UsKernelOverlayHost
{
    private const string Source = "coahuilite.universalsqueaker";
    private const string ManifestResourceName = "UniversalSqueaker.UI.Layout.Overlay.Schema2.xml";

    public static UiHost Create(IUsKernelOverlaySource source)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));

        UsKernelWidgetRegistrar.EnsureRegistered();

        UiLayoutManifest manifest = UiLayoutManifest.Parse(ReadManifest());

        var bindings = new UiBindings();
        bindings.BindReadOnly<string>("camera-readout", () => source.ReadoutText);

        UiHost host = VerseUiDiagnosticLog.CreateHost(
            UsUiDiagnostics.Consumer, Source,
            manifest,
            bindings,
            UsTheme.Surface(),
            VerseFerriteTextMetrics.Instance,
            new UsKernelTranslation(), options: UsUiDiagnostics.Options());
        UsUiDiagnostics.Adopt(host);
        return host;
    }

    private static string ReadManifest()
    {
        using Stream? stream = typeof(UsKernelOverlayHost).Assembly.GetManifestResourceStream(ManifestResourceName);
        if (stream == null)
        {
            throw new InvalidOperationException(
                "US.Overlay.ManifestMissing".Translate(ManifestResourceName));
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

/// <summary>Shared RimWorld translation seam for both kernel hosts (settings + overlay).</summary>
internal sealed class UsKernelTranslation : IUiTranslation
{
    private LoadedLanguage? activeLanguage, defaultLanguage;
    private object? activeKeyed, defaultKeyed;
    private string? activeFolder, defaultFolder;
    private bool devMode;
    private int revision;

    public string Translate(string key)
    {
        return key.Translate();
    }

    /// <summary>
    /// Observe the actual loaded language and its Keyed table, including the default fallback.
    /// Native reload clears and recreates the loaded languages even when their folder names match.
    /// Stable reads do not advance this Host-local clock; identities never depend on string hashes.
    /// </summary>
    public int TranslationRevision
    {
        get
        {
            LoadedLanguage? active = LanguageDatabase.activeLanguage;
            LoadedLanguage? fallback = LanguageDatabase.defaultLanguage;
            var keyed = active?.keyedReplacements;
            var fallbackKeyed = fallback?.keyedReplacements;
            bool currentDevMode = Prefs.DevMode;
            if (!ReferenceEquals(activeLanguage, active) || !ReferenceEquals(defaultLanguage, fallback)
                || !ReferenceEquals(activeKeyed, keyed) || !ReferenceEquals(defaultKeyed, fallbackKeyed)
                || activeFolder != active?.folderName || defaultFolder != fallback?.folderName
                || devMode != currentDevMode)
            {
                revision = checked(revision + 1);
                activeLanguage = active; defaultLanguage = fallback;
                activeKeyed = keyed; defaultKeyed = fallbackKeyed;
                activeFolder = active?.folderName; defaultFolder = fallback?.folderName;
                devMode = currentDevMode;
            }
            return revision;
        }
    }
}
