using Godot;

namespace SuperAxebot.SuperAxebotCode.Moves.View;

/// <summary>What the furnace is full of when it empties itself: molten metal, or what a boss's disc has made of
/// it. One for each disc, named for what comes out.</summary>
public enum EruptionBrew
{
    /// <summary>Molten metal, in the colour of the Axebot's glow.</summary>
    Molten,

    /// <summary>벤텀's ink: black and cold.</summary>
    Ink,

    /// <summary>폭포 거인's water: a wide torrent with foam on it.</summary>
    Torrent,

    /// <summary>The 혈족's: olive and yellow, as they are feathered.</summary>
    Flock,

    /// <summary>의식의 신수's: pale as its antlers, and half as wide again.</summary>
    Rite,

    /// <summary>라가불린 대모's: a soft mint stream with no heat in it.</summary>
    Slumber,

    /// <summary>영혼 물교기's: a pale flame that can be seen through.</summary>
    Soul,

    /// <summary>The crab's (분쇄자 and 로켓): violet, with a braced recovery after the hit.</summary>
    Volley,

    /// <summary>지식의 악마's: gold.</summary>
    Lore,

    /// <summary>탐's: blue as its hide, orange where it shines.</summary>
    Hunger
}

/// <summary>How a brew looks as it leaves the furnace.</summary>
/// <param name="Furnace">What it lights things with: the fire behind the grate, the glow, the first spit.</param>
/// <param name="Core">The stream across: its middle...</param>
/// <param name="Body">...most of it...</param>
/// <param name="Edge">...and its rim, and the lumps carried along in it.</param>
/// <param name="Sheen">The line of shine along its upper side.</param>
/// <param name="Flying">A drop of it in flight, from leaving to gone.</param>
/// <param name="Width">How wide the stream is; 1 is molten metal.</param>
/// <param name="Seen">How solid the stream is; under 1 it can be seen through.</param>
/// <param name="Glow">How much light it throws on the Axebot's own front.</param>
/// <param name="Landing">How much where it lands.</param>
/// <param name="Embers">Bright specks rise off it.</param>
/// <param name="Hot">The air shimmers over it.</param>
/// <param name="Splash">What bursts out where it lands, and is gone at once.</param>
/// <param name="Pools">True if it splashes on the floor underneath as well.</param>
public readonly record struct BrewLook(
    FurnacePalette Furnace, Color Core, Color Body, Color Edge, Color Sheen, Gradient Flying, BlotLook Splash,
    float Width = 1f, float Seen = 1f, float Glow = 0.6f, float Landing = 0.55f, bool Embers = true, bool Hot = true,
    bool Pools = false)
{
    /// <summary>The look of a brew.</summary>
    /// <param name="brew">Which.</param>
    /// <param name="own">The Axebot's own colours, which molten metal comes in.</param>
    public static BrewLook Of(EruptionBrew brew, FurnacePalette own) => brew switch
    {
        EruptionBrew.Ink => new BrewLook(InkColours.Furnace, InkColours.Body, InkColours.Black, InkColours.Edge,
            InkColours.Sheen, InkColours.Flying(), InkColours.Blot, Glow: 0.3f, Landing: 0f, Embers: false, Hot: false,
            Pools: true),
        EruptionBrew.Torrent => Cold(
            new FurnacePalette(Rgb(0.78f, 0.95f, 0.98f), Rgb(0.2f, 0.68f, 0.76f), Rgb(0.08f, 0.36f, 0.5f), Rgb(0.04f, 0.15f, 0.22f)),
            Rgb(0.8f, 0.94f, 0.96f), Rgb(0.17f, 0.62f, 0.7f), Rgb(0.07f, 0.34f, 0.48f), Rgb(0.95f, 0.99f, 1f)) with
        {
            Width = 1.3f, Glow = 0.35f, Landing = 0.25f, Pools = true
        },
        EruptionBrew.Flock => Fired(
            new FurnacePalette(Rgb(0.95f, 0.93f, 0.6f), Rgb(0.66f, 0.7f, 0.2f), Rgb(0.32f, 0.4f, 0.1f), Rgb(0.1f, 0.13f, 0.04f))),
        EruptionBrew.Rite => Fired(
            new FurnacePalette(Rgb(0.97f, 0.98f, 1f), Rgb(0.72f, 0.84f, 1f), Rgb(0.46f, 0.5f, 0.93f), Rgb(0.15f, 0.16f, 0.42f))) with
        {
            Width = 1.6f, Hot = false
        },
        EruptionBrew.Slumber => Cold(
            new FurnacePalette(Rgb(0.82f, 0.97f, 0.9f), Rgb(0.42f, 0.8f, 0.7f), Rgb(0.18f, 0.46f, 0.48f), Rgb(0.06f, 0.18f, 0.2f)),
            Rgb(0.78f, 0.95f, 0.86f), Rgb(0.42f, 0.78f, 0.7f), Rgb(0.2f, 0.5f, 0.52f), Rgb(0.96f, 1f, 0.96f)) with
        {
            Width = 1.1f, Glow = 0.45f, Landing = 0.3f
        },
        EruptionBrew.Soul => Cold(
            new FurnacePalette(Rgb(0.98f, 0.97f, 0.84f), Rgb(0.88f, 0.85f, 0.56f), Rgb(0.86f, 0.52f, 0.2f), Rgb(0.3f, 0.2f, 0.08f)),
            Rgb(0.98f, 0.97f, 0.86f), Rgb(0.9f, 0.87f, 0.6f), Rgb(0.88f, 0.54f, 0.2f), Rgb(1f, 1f, 0.94f)) with
        {
            Seen = 0.72f, Glow = 0.5f, Landing = 0.4f, Embers = true
        },
        EruptionBrew.Volley => Fired(
            new FurnacePalette(Rgb(0.9f, 0.8f, 1f), Rgb(0.6f, 0.38f, 0.92f), Rgb(0.24f, 0.2f, 0.56f), Rgb(0.08f, 0.07f, 0.22f))),
        EruptionBrew.Lore => Fired(
            new FurnacePalette(Rgb(1f, 0.96f, 0.68f), Rgb(0.93f, 0.74f, 0.2f), Rgb(0.55f, 0.36f, 0.1f), Rgb(0.2f, 0.12f, 0.04f))),
        EruptionBrew.Hunger => Cold(
            new FurnacePalette(Rgb(0.76f, 0.88f, 1f), Rgb(0.3f, 0.56f, 0.9f), Rgb(0.12f, 0.28f, 0.6f), Rgb(0.05f, 0.1f, 0.26f)),
            Rgb(0.42f, 0.66f, 0.9f), Rgb(0.24f, 0.48f, 0.8f), Rgb(0.1f, 0.24f, 0.52f), Rgb(0.96f, 0.6f, 0.18f)) with
        {
            Width = 1.15f, Glow = 0.5f, Landing = 0.4f
        },
        _ => Fired(own)
    };

    /// <summary>The brew a boss's disc gives, by the disc's name (as in the mod's list of discs); molten metal
    /// for a name that is not one.</summary>
    public static EruptionBrew OfDisc(string? disc) => disc switch
    {
        "Vantom" => EruptionBrew.Ink,
        "WaterfallGiant" => EruptionBrew.Torrent,
        "TheKin" => EruptionBrew.Flock,
        "CeremonialBeast" => EruptionBrew.Rite,
        "LagavulinMatriarch" => EruptionBrew.Slumber,
        "SoulFysh" => EruptionBrew.Soul,
        "EmperorCrab" => EruptionBrew.Volley,
        "KnowledgeDemon" => EruptionBrew.Lore,
        "TheInsatiable" => EruptionBrew.Hunger,
        _ => EruptionBrew.Molten
    };

    /// <summary>Something that burns: painted like molten metal, in these colours.</summary>
    private static BrewLook Fired(FurnacePalette palette) =>
        new(palette, palette.Hot, palette.Mid, palette.Deep, palette.Hot, palette.Cooling(),
            new BlotLook(palette.Deep, palette.Mid, palette.Hot, palette.Hot));

    /// <summary>Something that does not: no embers, no shimmer; a drop of it keeps its colour until it is gone.</summary>
    private static BrewLook Cold(FurnacePalette palette, Color core, Color body, Color edge, Color sheen) =>
        new(palette, core, body, edge, sheen,
            new Gradient { Offsets = [0f, 0.3f, 0.9f, 1f], Colors = [core, body, body, new Color(edge, 0f)] },
            new BlotLook(edge, body, sheen, core), Embers: false, Hot: false);

    private static Color Rgb(float r, float g, float b) => new(r, g, b);
}
