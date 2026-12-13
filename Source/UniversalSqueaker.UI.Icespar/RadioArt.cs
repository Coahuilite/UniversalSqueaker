using ProjectCalcite.Core.Contracts;
using ProjectCalcite.RimWorld.Api;

namespace UniversalSqueaker.UI.Icespar;

// One registration set per window. These pictures describe a control, object kind or
// assignment, never a live waveform, a loaded game texture or a playback receipt.
internal sealed class RadioArt : IDisposable
{
    internal enum Icon
    {
        Station, Packs, Faders, Speaker, Settings, Search, Pawn, Thing, World, Linked, Open,
        Power, Pitch, Clock
    }

    private const string Provider = "radio";
    private const long Revision = 1;
    private readonly Dictionary<Icon, UiImageSource> sources = new();
    private readonly List<IDisposable> leases = new();
    internal UiImageSource this[Icon icon] => sources[icon];

    internal void Register(ICalciteClient client)
    {
        var provider = client.Images.Qualify(Provider);
        void Add(Icon id, VectorIcon shape)
        {
            var key = id.ToString();
            leases.Add(client.Vectors.Register(Provider, key, Revision, shape));
            sources.Add(id, new(ImageKind.Vector, provider, key, Revision, Refresh.OnRevision));
        }

        Add(Icon.Station, Station());
        Add(Icon.Packs, LineArt("M4 10L16 4L28 10L16 16Z M4 16L16 22L28 16 M4 22L16 28L28 22"));
        Add(Icon.Faders, LineArt("M6 5V17 M6 23V27 M3 17H9V23H3Z M16 5V9 M16 15V27 M13 9H19V15H13Z M26 5V15 M26 21V27 M23 15H29V21H23Z"));
        Add(Icon.Speaker, LineArt("M4 12H10L17 6V26L10 20H4Z M21 11Q26 16 21 21 M25 7Q34 16 25 25"));
        Add(Icon.Settings, LineArt("M8 9L8 5L13 3L16 6L20 4L25 7V11L29 14V19L25 21V25L20 28L16 26L12 28L7 25V21L3 19V13Z M21 16C21 9 11 9 11 16C11 23 21 23 21 16Z"));
        Add(Icon.Search, LineArt("M22 13C22 1 4 1 4 13C4 25 22 25 22 13Z M20 20L28 28"));
        Add(Icon.Power, LineArt("M16 3V15 M10 7C0 13 4 28 16 28C28 28 32 13 22 7"));
        Add(Icon.Pitch, LineArt("M3 16H6C10 16 10 5 13 5C17 5 16 27 20 27C23 27 23 16 27 16H29"));
        Add(Icon.Clock, LineArt("M28 16C28 0 4 0 4 16C4 32 28 32 28 16Z M16 9V17L21 20"));

        Add(Icon.Pawn, Tile("M24 10C15 10 15 22 20 24C15 26 13 32 13 36Q24 41 35 36C35 32 33 26 28 24C33 22 33 10 24 10Z",
            new(238, 192, 255, 255), new(62, 48, 82, 255)));
        Add(Icon.Thing, Tile("M10 17L24 10L38 17V31L24 39L10 31Z M10 17L24 24L38 17 M24 24V39 M17 13.5L31 20.5V26",
            new(255, 209, 140, 255), new(67, 54, 48, 255)));
        Add(Icon.World, Tile("M38 24C38 5 10 5 10 24C10 43 38 43 38 24Z M10 24H38 M24 10C15 18 15 30 24 38C33 30 33 18 24 10Z",
            new(133, 222, 244, 255), new(29, 61, 79, 255)));
        Add(Icon.Open, new(new(0, 0, 44, 24), [
            Stroke("M3 12H12 M18 12H23 M29 12H40 M35 7L40 12L35 17", new(127, 151, 180, 255), 1.8f)]));
        Add(Icon.Linked, new(new(0, 0, 44, 24), [
            Stroke("M2 12H12 M32 12H42 M32 12C32 -1 12 -1 12 12C12 25 32 25 32 12Z M18 12L21 15L26 9",
                new(111, 230, 196, 255), 2)]));
    }

    public void Dispose()
    {
        foreach (var lease in leases) lease.Dispose();
        leases.Clear();
    }

    private static VectorPathSpec Fill(string path, UiColor color) =>
        new(path, VectorFillRule.Nonzero, color, null);

    private static VectorPathSpec Stroke(string path, UiColor color, float width) =>
        new(path, VectorFillRule.Nonzero, null, new VectorStroke(color, width, VectorCap.Round, VectorJoin.Round, 4));

    private static VectorIcon LineArt(string path) =>
        new(new(0, 0, 32, 32), [Stroke(path, new(171, 203, 227, 255), 2.2f)]);

    private static VectorIcon Tile(string path, UiColor ink, UiColor tint) =>
        new(new(0, 0, 48, 48), [
            Fill("M12 0H36Q48 0 48 12V36Q48 48 36 48H12Q0 48 0 36V12Q0 0 12 0Z", tint),
            Stroke(path, ink, 2.2f)]);

    // A two-band radio mast, an orbital arc and successive silhouettes of the night ridge.
    private static VectorIcon Station() => new(new(0, 0, 164, 108), [
        Fill("M10 0H154Q164 0 164 10V90H0V10Q0 0 10 0Z", new(28, 43, 72, 255)),
        Fill("M0 53Q76 22 164 37V90H0Z", new(45, 68, 102, 255)),
        Fill("M0 74Q96 26 164 47V91H0Z", new(78, 94, 134, 255)),
        Fill("M0 83Q94 47 164 55V92H0Z", new(186, 125, 114, 255)),
        Fill("M0 88Q98 52 164 62V94H0Z", new(250, 182, 116, 255)),
        Fill("M155 46C155 11 103 11 103 46C103 81 155 81 155 46Z", new(250, 189, 121, 46)),
        Fill("M149 46C149 19 109 19 109 46C109 73 149 73 149 46Z", new(255, 209, 135, 255)),
        Stroke("M10 73Q73 27 153 13", new(196, 227, 252, 131), 1),
        Stroke("M16 18H21 M18.5 15.5V20.5 M83 28H87 M85 26V30 M102 12H104 M34 50H35 M75 10H76 M145 16H147", new(240, 249, 255, 255), 1.5f),
        Fill("M0 78L18 70L28 75L43 67L59 72L73 61L95 70L112 60L120 63L137 51L146 57L151 54L164 61V97H0Z", new(62, 78, 113, 255)),
        Fill("M0 85L25 77L49 84L72 76L91 83L106 78L125 67L140 72L164 65V100H0Z", new(29, 51, 78, 255)),
        Stroke("M41 83L54 36L67 83 M45 70L60 59H48L64 73 M40 83H68 M54 36V75", new(196, 223, 243, 255), 2),
        Fill("M59 33C59 26 49 26 49 33C49 40 59 40 59 33Z", new(255, 208, 127, 255)),
        Stroke("M46 25Q38 33 46 41 M62 25Q70 33 62 41 M40 20Q27 33 40 46 M68 20Q81 33 68 46", new(255, 219, 155, 255), 2.5f),
        Fill("M0 82L14 85L29 78L42 81L55 77L72 83L91 87L107 84L132 90L164 74V99Q164 108 155 108H9Q0 108 0 99Z", new(13, 28, 45, 255)),
        Stroke("M90 92H97 M100 92H117 M84 96H96 M73 100H82 M110 96H114", new(122, 195, 211, 198), 1.3f)
    ]);
}
