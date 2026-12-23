using System;
using System.IO;
using System.Linq;
using System.Reflection;
using RimWorld;
using UniversalSqueaker.Hosting;
using UnityEngine;
using Verse;

namespace UniversalSqueaker;

internal sealed class AboutWindow : Window
{
    private static readonly Assembly Entry = typeof(UniversalSqueakerMod).Assembly;
    internal static readonly string ModVersion = Entry.GetName().Version!.ToString(3);
    private readonly UsHostBinding binding;
    private readonly IUsSettingsSession? session;
    private readonly string? build, distribution, providerId, providerName;
    private bool? copied;

    internal AboutWindow(string root, UsHostBinding binding, IUsSettingsSession? session)
    {
        this.binding = binding;
        this.session = session;
        (build, distribution) = ReadBuild(root);
        string id = binding.CarrierPackageId;
        if (id.Length > 0 && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_'))
        {
            providerId = id;
            providerName = LoadedModManager.RunningModsListForReading.FirstOrDefault(mod =>
                UsBootstrapLayer.NormalizePackageId(UsPackageIdentity.Of(mod)) == id)?.Name ?? id;
        }
        layer = WindowLayer.Dialog;
        doCloseX = true;
        forcePause = true;
        preventCameraMotion = true;
        absorbInputAroundWindow = true;
        closeOnCancel = true;
        draggable = true;
    }

    // The channel belongs to the player package. Never display arbitrary file contents or
    // attribute another checkout's label to the loaded entry assembly.
    private static (string? Build, string? Distribution) ReadBuild(string root)
    {
        string? info = Entry.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        string? revision = info?.Split('+').Last();
        if (revision is not { Length: 40 } || !revision.All(char.IsAsciiHexDigit)) return (null, null);
        try
        {
            using var file = File.OpenText(Path.Combine(root, "version.txt"));
            if (file.BaseStream.Length <= 1024 && file.ReadLine() == "UniversalSqueaker " + ModVersion)
            {
                string? channel = file.ReadLine() switch
                {
                    "build=github" => "GitHub",
                    "build=steam" => "Steam",
                    "build=development-native" => "Development (native)",
                    "build=development-icespar" => "Development (Icespar)",
                    _ => null
                };
                if (file.ReadLine() is { } line && line.StartsWith("commit=", StringComparison.Ordinal))
                {
                    string label = line[7..];
                    string hash = label.EndsWith("-dirty", StringComparison.Ordinal) ? label[..^6] : label;
                    if (hash.Length >= 7 && revision.StartsWith(hash, StringComparison.Ordinal))
                        return (label, channel);
                }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return (revision[..7], null);
    }

    public override Vector2 InitialSize => new(520f, 450f);

    public override void DoWindowContents(Rect inRect)
    {
        using var style = TextBlock.Default();
        using (new TextBlock(GameFont.Medium, TextAnchor.MiddleLeft))
            Widgets.Label(new Rect(0f, 0f, inRect.width - 30f, 36f), "US.About.Title".Translate());

        // Only the elected, attached instance can identify the kernel. Hosting verifies its
        // epoch before attaching, even when a different mod supplies the kernel.
        var kernel = binding.IsAccepted ? DiscoveryRuntime.Kernel : null;
        string? version = kernel?.GetType().Assembly.GetName().Version?.ToString();
        string? epoch = kernel == null ? null : OfficialPair.Epoch.ToString();
        string status = kernel == null ? "Unavailable" : binding.IsReady ? "Ready" : "Starting";
        string game = VersionControl.CurrentVersionStringWithRev;
        float y = 44f;
        Row("US.About.Mod", ModVersion);
        Row("US.About.Build", build);
        Row("US.About.Distribution", distribution);
        y += 8f;
        Row("US.About.Kernel", version);
        Row("US.About.Status", status switch
        {
            "Ready" => "US.About.Ready".Translate(),
            "Starting" => "US.About.Starting".Translate(),
            _ => "US.About.Unavailable".Translate()
        });
        Row("US.About.Provider", kernel == null ? null : providerName, providerId);
        Row("US.About.Epoch", epoch);
        Row("US.About.Game", game);

        float bottom = inRect.yMax - 38f;
        if (Widgets.ButtonText(new Rect(0f, bottom, 260f, 38f), "US.About.Copy".Translate()))
        {
            var output = binding.IsReady && session?.Read() is { Readable: true } state ? state.Output : null;
            var table = output == null ? "Unknown" : output.UseFallbackTable ? "Enabled" : "Disabled";
            copied = Copy(string.Join("\n",
                $"Universal Squeaker: {ModVersion}", $"Build: {build ?? "Unknown"}",
                $"Distribution: {distribution ?? "Unknown"}", $"Kernel: {version ?? "Unknown"}",
                $"Kernel provider: {(kernel == null ? null : providerId) ?? "Unknown"}",
                $"Kernel status: {status}", $"API epoch: {epoch ?? "Unknown"}", $"RimWorld: {game}",
                $"Playback mode: {output?.Mode.ToString() ?? "Unknown"}", $"Fallback table: {table}"));
        }
        if (Widgets.ButtonText(new Rect(inRect.xMax - 140f, bottom, 140f, 38f), "US.Basic.Close".Translate()))
            Close();
        if (copied.HasValue)
        {
            using var feedback = new TextBlock(TextAnchor.MiddleLeft, copied.Value ? ColorLibrary.LightGreen : ColorLibrary.RedReadable);
            Widgets.Label(new Rect(0f, bottom - 46f, inRect.width, 44f),
                (copied.Value ? "US.About.Copied" : "US.About.CopyFailed").Translate());
        }

        void Row(string key, string? value, string? tip = null)
        {
            var row = new Rect(0f, y, inRect.width, 32f);
            using (new TextBlock(TextAnchor.MiddleLeft, new Color32(179, 190, 195, 255)))
                Widgets.Label(row, key.Translate());
            row.xMin += 184f;
            using (new TextBlock(TextAnchor.MiddleLeft))
                Widgets.LabelEllipses(row, value ?? "US.Footer.Build.Unknown".Translate().ToString());
            if (tip != null && value != null) TooltipHandler.TipRegion(row, value + "\n" + tip);
            y += row.height;
        }
    }

    private static bool Copy(string text)
    {
        try
        {
            GUIUtility.systemCopyBuffer = text;
            return GUIUtility.systemCopyBuffer?.ReplaceLineEndings("\n") == text;
        }
        catch (Exception) { return false; } // A platform clipboard failure must leave the dialog usable.
    }
}
