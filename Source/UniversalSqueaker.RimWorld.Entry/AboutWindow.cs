using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using RimWorld;
using UniversalSqueaker.Hosting;
using UnityEngine;
using Verse;

namespace UniversalSqueaker;

internal sealed class AboutWindow : Window
{
    private static readonly Assembly Entry = typeof(UniversalSqueakerMod).Assembly;
    private static readonly Assembly Bootstrap = typeof(UsHostBinding).Assembly;
    internal static readonly string ModVersion = Entry.GetName().Version!.ToString(3);
    private static readonly string BootstrapVersion = Bootstrap.GetName().Version?.ToString(3) ?? "";
    private readonly UsHostBinding binding;
    private readonly IUsRuntimeSettings? session;
    private readonly string? build, distribution, entrySha256;
    private readonly string? frameworkProviderId, frameworkProviderName, frameworkSha256;
    private readonly string? bootstrapProviderId, bootstrapProviderName, bootstrapSha256;
    private bool? copied;

    internal AboutWindow(string root, UsHostBinding binding, IUsRuntimeSettings? session)
    {
        this.binding = binding;
        this.session = session;
        (build, distribution) = ReadBuild(root);
        entrySha256 = ReadDigest(Entry.Location);
        (frameworkProviderId, frameworkProviderName) = ResolveProvider(binding.CarrierPackageId);
        frameworkSha256 = NonEmpty(binding.FrameworkSha256);
        (bootstrapProviderId, bootstrapProviderName) = ResolveProvider(binding.BootstrapCarrierPackageId);
        bootstrapSha256 = NonEmpty(binding.BootstrapSha256) ?? ReadDigest(Bootstrap.Location);
        layer = WindowLayer.Dialog;
        doCloseX = true;
        forcePause = true;
        preventCameraMotion = true;
        absorbInputAroundWindow = true;
        closeOnCancel = true;
        draggable = true;
    }

    private static string? NonEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static (string? Id, string? Name) ResolveProvider(string id)
    {
        if (id.Length == 0 || !id.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_'))
            return (null, null);
        string name = LoadedModManager.RunningModsListForReading.FirstOrDefault(mod =>
            string.Equals(UsPackageIdentity.Of(mod), id, StringComparison.OrdinalIgnoreCase))?.Name ?? id;
        return (id, name);
    }

    private static string? ReadDigest(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        try
        {
            using var stream = File.OpenRead(path);
            return Convert.ToHexStringLower(SHA256.HashData(stream));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }
    }

    private static string? ShortDigest(string? digest) => digest is { Length: > 16 } ? digest[..16] + "..." : digest;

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

    public override Vector2 InitialSize => new(560f, 560f);

    public override void DoWindowContents(Rect inRect)
    {
        using var style = TextBlock.Default();
        using (new TextBlock(GameFont.Medium, TextAnchor.MiddleLeft))
            Widgets.Label(new Rect(0f, 0f, inRect.width - 30f, 36f), "US.About.Title".Translate());

        string? version = binding.IsAccepted ? binding.FrameworkVersion : null;
        string? epoch = Bootstrap.GetName().Version?.Major.ToString();
        string status = !binding.IsAccepted || binding.Failure.Length != 0 ? "Unavailable"
            : binding.IsReady ? "Ready" : "Starting";
        string game = VersionControl.CurrentVersionStringWithRev;
        float y = 42f;
        Row("US.About.Mod", ModVersion, UniversalSqueakerMod.PackageId);
        Row("US.About.Build", build);
        Row("US.About.Distribution", distribution);
        Row("US.About.ModSha256", ShortDigest(entrySha256), entrySha256);
        y += 6f;
        Row("US.About.Kernel", version);
        Row("US.About.Status", status switch
        {
            "Ready" => "US.About.Ready".Translate(),
            "Starting" => "US.About.Starting".Translate(),
            _ => "US.About.Unavailable".Translate()
        });
        Row("US.About.Provider", frameworkProviderName, frameworkProviderId);
        Row("US.About.FrameworkSha256", ShortDigest(frameworkSha256), frameworkSha256);
        y += 6f;
        Row("US.About.Bootstrap", string.IsNullOrEmpty(BootstrapVersion) ? epoch : $"{BootstrapVersion} (P{epoch})");
        Row("US.About.BootstrapProvider", bootstrapProviderName, bootstrapProviderId);
        Row("US.About.BootstrapSha256", ShortDigest(bootstrapSha256), bootstrapSha256);
        y += 6f;
        Row("US.About.Game", game);

        float bottom = inRect.yMax - 38f;
        if (Widgets.ButtonText(new Rect(0f, bottom, 260f, 38f), "US.About.Copy".Translate()))
        {
            var output = binding.IsReady && session?.Read() is { Readable: true } state ? state.Output : null;
            var playback = output == null ? "Unknown" : output.Enabled ? "Enabled" : "Disabled";
            copied = Copy(string.Join("\n",
                $"Universal Squeaker: {ModVersion} ({UniversalSqueakerMod.PackageId})",
                $"Entry SHA-256: {entrySha256 ?? "Unknown"}",
                $"Build: {build ?? "Unknown"}",
                $"Distribution: {distribution ?? "Unknown"}",
                $"Framework: {version ?? "Unknown"}",
                $"Framework provider: {frameworkProviderId ?? "Unknown"}",
                $"Framework SHA-256: {frameworkSha256 ?? "Unknown"}",
                $"Framework status: {status}",
                $"Bootstrap: {BootstrapVersion} (protocol {epoch ?? "Unknown"})",
                $"Bootstrap provider: {bootstrapProviderId ?? "Unknown"}",
                $"Bootstrap SHA-256: {bootstrapSha256 ?? "Unknown"}",
                $"RimWorld: {game}",
                $"US playback: {playback}"));
        }
        if (Widgets.ButtonText(new Rect(inRect.xMax - 140f, bottom, 140f, 38f), "US.Basic.Close".Translate()))
            Close();
        if (copied.HasValue)
        {
            using var feedback = new TextBlock(TextAnchor.MiddleLeft, copied.Value ? ColorLibrary.LightGreen : ColorLibrary.RedReadable);
            Widgets.Label(new Rect(0f, bottom - 40f, inRect.width, 36f),
                (copied.Value ? "US.About.Copied" : "US.About.CopyFailed").Translate());
        }

        void Row(string key, string? value, string? tip = null)
        {
            var row = new Rect(0f, y, inRect.width, 28f);
            using (new TextBlock(TextAnchor.MiddleLeft, new Color32(179, 190, 195, 255)))
                Widgets.Label(row, key.Translate());
            row.xMin += 196f;
            using (new TextBlock(TextAnchor.MiddleLeft))
                Widgets.LabelEllipses(row, value ?? "US.Footer.Build.Unknown".Translate().ToString());
            if (tip != null && value != null) TooltipHandler.TipRegion(row, tip == value ? value : value + "\n" + tip);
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
