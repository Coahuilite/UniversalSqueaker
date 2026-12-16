using System.Globalization;
using System.Text;
using System.Xml.Linq;
using Icespar.Core.Contracts;
using Icespar.RimWorld.Api;
using Icespar.RimWorld.Draw;
using RimWorld;
using UnityEngine;
using Verse;

namespace UniversalSqueaker.UI.Icespar;

// Game art is borrowed for this window, never adopted by ImageVersion. A missing
// thumbnail affects only presentation, not the target, pack or its eligibility.
internal sealed class RadioArt : IImageProvider, IDisposable
{
    internal enum Icon { Station, Packs, Faders, Speaker, Settings, Power, Pitch, Clock, Ruler, Linked, Open }

    private const string Provider = "radio";
    private const string Objects = "subjects";
    private const long Revision = 6;
    private readonly Dictionary<Icon, UiImageSource> sources = new();
    private readonly Dictionary<string, Texture2D> icons = new(StringComparer.Ordinal);
    private readonly PawnIcons pawnIcons = new();
    private readonly List<IDisposable> leases = new();
    private string subjects = "";
    internal UiImageSource this[Icon icon] => sources[icon];

    internal UiImageSource Thumbnail(SettingsTarget target)
    {
        if (target.Kind == SettingsKind.Pawn)
            return target.Child.Length == 0 ? Portrait(target.DefName, false) : Portrait(target.Child, true);
        string key = target.Kind + "." + target.DefName;
        if (!icons.ContainsKey(key)) icons.Add(key, ResolveIcon(target));
        return new(ImageKind.Bitmap, subjects, key, 1, Refresh.WhileVisible);
    }

    internal UiImageSource Thumbnail(SettingsDefinition d) => Portrait(d.DefName, d.IsXenotype);

    private UiImageSource Portrait(string name, bool xenotype)
    {
        string key = (xenotype ? "Xenotype." : "Pawn.") + name;
        if (!icons.ContainsKey(key)) icons.Add(key, pawnIcons.Get(name, xenotype));
        return new(ImageKind.Bitmap, subjects, key, 1, Refresh.WhileVisible);
    }

    private static Texture2D ResolveIcon(SettingsTarget target)
    {
        if (target.Kind == SettingsKind.WorldObject)
        {
            var def = DefDatabase<WorldObjectDef>.GetNamedSilentFail(target.DefName);
            string? path = string.IsNullOrEmpty(def?.expandingIconTexture) ? def?.texture : def.expandingIconTexture;
            var map = string.IsNullOrEmpty(path) ? null : ContentFinder<Texture2D>.Get(path, false);
            return map != null && map != BaseContent.BadTex ? map : TexButton.ShowOtherFactionBases;
        }
        var icon = DefDatabase<ThingDef>.GetNamedSilentFail(target.DefName)?.uiIcon;
        return icon != null && icon != BaseContent.BadTex ? icon : TexButton.CategorizedResourceReadout;
    }

    public ImageResolution Resolve(in ImageRequest request) =>
        icons.TryGetValue(request.Source.ResourceKey, out var icon) && icon != null
            ? ImageResolution.Ready(icon) : ImageResolution.Unavailable;

    internal void Register(IUiClient client)
    {
        subjects = client.Images.Qualify(Objects);
        leases.Add(client.Images.Register(Objects, this));
        var provider = client.Images.Qualify(Provider);
        void Add(Icon id, VectorIcon shape)
        {
            var key = id.ToString();
            leases.Add(client.Vectors.Register(Provider, key, Revision, shape));
            sources.Add(id, new(ImageKind.Vector, provider, key, Revision, Refresh.OnRevision));
        }

        Add(Icon.Station, Logo());
        Add(Icon.Ruler, Ruler());
        Add(Icon.Packs, LineArt("M4 10L16 4L28 10L16 16Z M4 16L16 22L28 16 M4 22L16 28L28 22"));
        Add(Icon.Faders, LineArt("M6 5V17 M6 23V27 M3 17H9V23H3Z M16 5V9 M16 15V27 M13 9H19V15H13Z M26 5V15 M26 21V27 M23 15H29V21H23Z"));
        Add(Icon.Speaker, LineArt("M4 12H10L17 6V26L10 20H4Z M21 11Q26 16 21 21 M25 7Q34 16 25 25"));
        Add(Icon.Settings, LineArt("M8 9L8 5L13 3L16 6L20 4L25 7V11L29 14V19L25 21V25L20 28L16 26L12 28L7 25V21L3 19V13Z M21 16C21 9 11 9 11 16C11 23 21 23 21 16Z"));
        Add(Icon.Power, LineArt("M16 3V15 M10 7C0 13 4 28 16 28C28 28 32 13 22 7"));
        Add(Icon.Pitch, LineArt("M3 16H6C10 16 10 5 13 5C17 5 16 27 20 27C23 27 23 16 27 16H29"));
        Add(Icon.Clock, LineArt("M28 16C28 0 4 0 4 16C4 32 28 32 28 16Z M16 9V17L21 20"));

        // The contacts show the current choice, never a signal meter or playback.
        var open = new UiColor(152, 180, 201, 220);
        var linked = new UiColor(130, 239, 212, 255);
        Add(Icon.Open, new(new(0, 0, 56, 24), [
            Stroke("M2 12H18 M38 12H54", open, 1.6f),
            Stroke("M18 12h0.2 M38 12h0.2", open, 6)]));
        Add(Icon.Linked, new(new(0, 0, 56, 24), [
            Stroke("M2 12H54", linked, 2), Stroke("M28 12h0.2", linked, 8)]));
    }

    public void Dispose()
    {
        foreach (var lease in leases) lease.Dispose();
        leases.Clear();
        icons.Clear();
    }

    // The embedded mark is three flat paths on a 96-unit canvas. No second copy of
    // its curves or colours in code and no SVG runtime dependency.
    private static VectorIcon Logo()
    {
        using var stream = typeof(RadioArt).Assembly.GetManifestResourceStream("UniversalSqueaker.svg")!;
        var svg = XElement.Load(stream);
        return new(new(0, 0, 96, 96), [.. svg.Elements(svg.Name.Namespace + "path").Select(path =>
        {
            var rgb = Convert.FromHexString(path.Attribute("fill")!.Value[1..]);
            return new VectorPathSpec(path.Attribute("d")!.Value, VectorFillRule.Nonzero,
                new UiColor(rgb[0], rgb[1], rgb[2], 255), null);
        })]);
    }

    private static VectorPathSpec Stroke(string path, UiColor color, float width) =>
        new(path, VectorFillRule.Nonzero, null, new VectorStroke(color, width, VectorCap.Round, VectorJoin.Round, 4));

    private static VectorIcon LineArt(string path) =>
        new(new(0, 0, 32, 32), [Stroke(path, new(168, 208, 236, 255), 2.2f)]);

    // Logical content size of levelBar in the fixed rail. The scale artwork
    // shares its origin; the provider owns the thumb inset and hit testing.
    private static VectorIcon Ruler()
    {
        const float width = 164, barHeight = 34;
        float inset = UiSliderScale.TrackInset(width, barHeight);
        var major = new StringBuilder();
        var minor = new StringBuilder();
        for (int percent = 0; percent <= 100; percent += 5)
        {
            float position = SettingsModel.VolumeScale.PositionOf(percent)
                ?? throw new InvalidOperationException("Tick outside the volume scale.");
            float x = inset + (width - 2 * inset) * position;
            bool step = percent % 10 == 0;
            int top = percent % 50 == 0 ? 2 : step ? 5 : 9;
            (step ? major : minor).Append(CultureInfo.InvariantCulture, $"M{x:0.###} 12V{top}");
        }
        return new(new(0, 0, width, 13), [
            Stroke(major.ToString(), new(188, 211, 237, 255), 1.6f),
            Stroke(minor.ToString(), new(130, 164, 197, 255), 1.2f)]);
    }
}
