using ProjectCalcite.Core.Contracts;
using ProjectCalcite.RimWorld.Api;

namespace UniversalSqueaker.UI.Icespar;

// One registration set per window. These pictures describe a control, object kind or
// assignment, never a live waveform, a loaded game texture or a playback receipt.
internal sealed partial class RadioArt : IDisposable
{
    internal enum Icon
    {
        Station, Packs, Faders, Speaker, Settings, Search, Pawn, Thing, World, Linked, Open,
        Power, Pitch, Clock, Tape, Ruler, West, East
    }

    private const string Provider = "radio";
    private const long Revision = 2;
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

        Add(Icon.Station, Microphone());
        Add(Icon.Ruler, Ruler());
        var skyline = Horizon();
        Add(Icon.West, skyline);
        Add(Icon.East, new(new(378, 0, 378, 192), skyline.Paths));
        Add(Icon.Packs, LineArt("M4 10L16 4L28 10L16 16Z M4 16L16 22L28 16 M4 22L16 28L28 22"));
        Add(Icon.Faders, LineArt("M6 5V17 M6 23V27 M3 17H9V23H3Z M16 5V9 M16 15V27 M13 9H19V15H13Z M26 5V15 M26 21V27 M23 15H29V21H23Z"));
        Add(Icon.Speaker, LineArt("M4 12H10L17 6V26L10 20H4Z M21 11Q26 16 21 21 M25 7Q34 16 25 25"));
        Add(Icon.Settings, LineArt("M8 9L8 5L13 3L16 6L20 4L25 7V11L29 14V19L25 21V25L20 28L16 26L12 28L7 25V21L3 19V13Z M21 16C21 9 11 9 11 16C11 23 21 23 21 16Z"));
        Add(Icon.Search, LineArt("M22 13C22 1 4 1 4 13C4 25 22 25 22 13Z M20 20L28 28"));
        Add(Icon.Power, LineArt("M16 3V15 M10 7C0 13 4 28 16 28C28 28 32 13 22 7"));
        Add(Icon.Pitch, LineArt("M3 16H6C10 16 10 5 13 5C17 5 16 27 20 27C23 27 23 16 27 16H29"));
        Add(Icon.Clock, LineArt("M28 16C28 0 4 0 4 16C4 32 28 32 28 16Z M16 9V17L21 20"));

        Add(Icon.Pawn, new(new(0, 0, 56, 56), [
            Fill("M6 41L2 25L11 10L28 4L45 10L54 25L50 41L28 53Z", new(110, 80, 151, 90)),
            Fill("M10 47Q10 36 22 34L34 34Q46 36 46 47L28 53Z", new(157, 125, 211, 255)),
            Fill("M17 37L28 42L39 37L35 46H21Z", new(64, 57, 114, 255)),
            Fill("M12 24C12 2 44 2 44 24V30Q42 39 28 39Q14 39 12 30Z", new(220, 194, 255, 255)),
            Fill("M17 22Q28 17 39 22Q43 35 28 35Q13 35 17 22Z", new(45, 40, 83, 255)),
            Stroke("M22 24L27 23 M35 24H36 M12 25V29 M44 25V29", new(160, 235, 255, 255), 2.6f),
            Stroke("M15 16Q21 7 31 10", White, 2)]));
        Add(Icon.Thing, new(new(0, 0, 56, 56), [
            Fill("M28 1L53 14V42L28 55L3 42V14Z", new(236, 157, 73, 46)),
            Fill("M28 6L48 16L28 27L8 16Z", new(255, 217, 142, 255)),
            Fill("M8 16L28 27V50L8 39Z", new(211, 133, 66, 255)),
            Fill("M48 16L28 27V50L48 39Z", new(124, 73, 55, 255)),
            Stroke("M8 16L28 6L48 16V39L28 50L8 39Z M8 16L28 27L48 16 M28 27V50", Gold, 1.6f),
            Fill("M14 13L20 10L40 20V32L37 31L34 35V23Z", new(116, 63, 40, 255)),
            Fill("M34 23L40 20V32L37 31L34 35Z", Gold),
            Stroke("M13 34L18 37 M13 30L23 35", new(255, 236, 193, 255), 1.6f)]));
        Add(Icon.World, new(new(0, 0, 56, 56), [
            Fill("M51 28C51 -3 5 -3 5 28C5 59 51 59 51 28Z", new(52, 195, 245, 48)),
            Fill("M47 28C47 3 9 3 9 28C9 53 47 53 47 28Z", new(43, 124, 176, 255)),
            Fill("M9 26Q11 11 26 9L32 12L25 15L24 19L20 19L17 24L21 27L24 27L29 31L22 42L18 34L18 30L13 28Z M33 23L38 17L44 18L47 26L43 31H40L37 39L33 35L34 29L30 26Z",
                new(106, 231, 216, 255)),
            Fill("M43 16C49 25 38 45 16 42C34 57 57 34 43 16Z", new(7, 37, 93, 130)),
            Stroke("M10 23C13 10 26 6 36 11 M52 18Q58 28 22 38Q-3 44 6 32", new(180, 241, 255, 255), 1.8f),
            Stroke("M42 5V11 M39 8H45 M9 46H10", White, 1.7f)]));
        Add(Icon.Tape, new(new(0, 0, 56, 56), [
            Fill("M4 14Q4 10 8 10H48Q52 10 52 14V42Q52 46 48 46H8Q4 46 4 42Z", Gold),
            Fill("M8 17H48V30H8Z M14 44L17 36H39L42 44Z", new(46, 54, 79, 255)),
            Stroke("M21 23C21 17 12 17 12 23C12 29 21 29 21 23Z M44 23C44 17 35 17 35 23C35 29 44 29 44 23Z M25 23H31", Mint, 2),
            Stroke("M8 32H48 M22 40H34", new(191, 104, 65, 255), 2.4f)]));

        // A pair of unlatched sockets should not resemble a one-way route.
        Add(Icon.Open, new(new(0, 0, 84, 36), [
            Stroke("M2 18H20 M64 18H82 M35 18H36 M42 18H43 M49 18H50", new(107, 138, 171, 255), 2),
            Stroke("M19 14H26V22H19Z M29 12V24 M65 14H58V22H65Z M55 12V24", new(159, 189, 213, 255), 1.8f)]));
        Add(Icon.Linked, new(new(0, 0, 84, 36), [
            Stroke("M3 18H81", new(58, 249, 215, 46), 7),
            Stroke("M3 18H81", Mint, 2),
            Fill("M59 18C59 -5 25 -5 25 18C25 41 59 41 59 18Z", new(22, 73, 82, 255)),
            Fill("M54 18C54 2 30 2 30 18C30 34 54 34 54 18Z", Mint),
            Stroke("M37 18L41 22L48 14", new(11, 50, 64, 255), 2.8f),
            Stroke("M8 15V21 M76 15V21", Mint, 2.5f)]));
    }

    public void Dispose()
    {
        foreach (var lease in leases) lease.Dispose();
        leases.Clear();
    }

    private static readonly UiColor Gold = new(255, 209, 134, 255);
    private static readonly UiColor Mint = new(105, 240, 203, 255);
    private static readonly UiColor White = new(235, 250, 255, 255);

    private static VectorPathSpec Fill(string path, UiColor color) =>
        new(path, VectorFillRule.Nonzero, color, null);

    private static VectorPathSpec Stroke(string path, UiColor color, float width) =>
        new(path, VectorFillRule.Nonzero, null, new VectorStroke(color, width, VectorCap.Round, VectorJoin.Round, 4));

    private static VectorIcon LineArt(string path) =>
        new(new(0, 0, 32, 32), [Stroke(path, new(168, 208, 236, 255), 2.2f)]);

    // The major ticks align with the ten-point step of the volume control.
    private static VectorIcon Ruler() => new(new(0, 0, 164, 13), [
        Stroke("M2 12V2 M18 12V5 M34 12V5 M50 12V5 M66 12V5 M82 12V2 M98 12V5 M114 12V5 M130 12V5 M146 12V5 M162 12V2",
            new(175, 201, 230, 255), 1.5f),
        Stroke("M10 12V9 M26 12V9 M42 12V9 M58 12V9 M74 12V9 M90 12V9 M106 12V9 M122 12V9 M138 12V9 M154 12V9",
            new(122, 154, 187, 255), 1.2f)]);

    private static VectorIcon Microphone() => new(new(0, 0, 164, 128), [
        Fill("M135 62C135 -7 29 -7 29 62C29 131 135 131 135 62Z", new(39, 70, 108, 80)),
        Fill("M125 62C125 5 39 5 39 62C39 119 125 119 125 62Z", new(37, 82, 117, 110)),
        Stroke("M28 63C28 -7 136 -7 136 63C136 133 28 133 28 63Z", new(91, 138, 171, 110), 1),
        Stroke("M18 89C-1 69 130 19 148 32C162 48 31 105 18 89Z", new(112, 198, 222, 181), 1.4f),
        Stroke("M18 25H26 M22 21V29 M133 91H139 M136 88V94 M110 9H111 M23 58H24 M49 111H50 M143 61H144", White, 1.6f),
        Stroke("M13 38H14 M153 80H154 M46 50H47 M39 97H40 M95 16H96 M128 20H129", Gold, 2.6f),
        Fill("M61 39C61 12 103 12 103 39V65C103 92 61 92 61 65Z", Gold),
        Fill("M86 20Q103 23 103 39V66Q101 82 84 85C97 70 98 30 86 20Z", new(223, 138, 80, 255)),
        Stroke("M64 38H74 M64 46H74 M64 54H74 M64 62H74 M90 38H100 M90 46H100 M90 54H100 M90 62H100",
            new(46, 41, 54, 255), 4),
        Stroke("M82 31V70 M76 26Q68 28 67 33", new(255, 241, 185, 255), 3),
        Stroke("M53 57V66C53 102 111 102 111 66V57 M82 94V107 M66 110H98", Gold, 4),
        Stroke("M48 35Q40 45 48 55 M116 35Q124 45 116 55 M42 30Q29 45 42 60 M122 30Q135 45 122 60", Mint, 2),
        Stroke("M13 90H14 M143 32H144", Mint, 5)]);
}
