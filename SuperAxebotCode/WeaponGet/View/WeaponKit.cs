using Godot;
using SuperAxebot.SuperAxebotCode.Moves.View;

namespace SuperAxebot.SuperAxebotCode.WeaponGet.View;

/// <summary>What happens to the enemies a weapon is shown off on: each says in a picture what the weapon's
/// disc does to 대분화.</summary>
public enum WeaponAct
{
    /// <summary>벤텀 (약화): black with ink, they sag under it.</summary>
    Drench,

    /// <summary>폭포 거인 (damage by 방어도): the torrent carries them off.</summary>
    Wash,

    /// <summary>혈족 (the companion attacks too): a small Axebot comes bouncing in and lands on each of them.</summary>
    Buddy,

    /// <summary>의식의 신수 (힘 counts twice): they are sent into the sky.</summary>
    Launch,

    /// <summary>라가불린 대모 (힘 lost): they shrink and nod off.</summary>
    Sleep,

    /// <summary>영혼 물교기 (cannot be blocked): they put shields up, and it goes through shields and all.</summary>
    Pierce,

    /// <summary>The crab (fires once more): it comes, and comes back.</summary>
    Twice,

    /// <summary>지식의 악마 (cards drawn): a ring of signs on each, and two cards fly to the hand.</summary>
    Lore,

    /// <summary>탐 (heals on a kill): they are swallowed up, and what was in them flies to the Axebot.</summary>
    Devour
}

/// <summary>What is particular to one boss's weapon in the show.</summary>
/// <param name="Brew">What it makes of 대분화.</param>
/// <param name="Act">What the enemies do when it is shown off on them.</param>
/// <param name="Emblem">The sign on its disc's label: 0 a crescent, 1 falling water, 2 three dots, 3 antlers,
/// 4 a closed eye, 5 a flame, 6 a pincer, 7 an open eye, 8 a ring of teeth.</param>
/// <param name="Colour">Its colour: the Axebot's glow once it is taken, and the light in the room.</param>
/// <param name="DiscDark">The disc: its dark...</param>
/// <param name="DiscBody">...its grooves...</param>
/// <param name="DiscPale">...and its rim and its sign.</param>
public sealed record WeaponKit(EruptionBrew Brew, WeaponAct Act, int Emblem, Color Colour, Color DiscDark, Color DiscBody, Color DiscPale)
{
    /// <summary>The kit for a boss's disc, by the disc's name (as in the mod's list of discs); 벤텀's for a
    /// name that is not one.</summary>
    public static WeaponKit Of(string disc) => disc switch
    {
        "WaterfallGiant" => new WeaponKit(EruptionBrew.Torrent, WeaponAct.Wash, 1, Rgb(0.2f, 0.68f, 0.76f),
            Rgb(0.06f, 0.2f, 0.28f), Rgb(0.1f, 0.32f, 0.42f), Rgb(0.8f, 0.94f, 0.96f)),
        "TheKin" => new WeaponKit(EruptionBrew.Flock, WeaponAct.Buddy, 2, Rgb(0.66f, 0.7f, 0.2f),
            Rgb(0.1f, 0.12f, 0.05f), Rgb(0.2f, 0.24f, 0.08f), Rgb(0.9f, 0.88f, 0.62f)),
        "CeremonialBeast" => new WeaponKit(EruptionBrew.Rite, WeaponAct.Launch, 3, Rgb(0.7f, 0.82f, 1f),
            Rgb(0.13f, 0.14f, 0.36f), Rgb(0.22f, 0.25f, 0.55f), Rgb(0.97f, 0.98f, 1f)),
        "LagavulinMatriarch" => new WeaponKit(EruptionBrew.Slumber, WeaponAct.Sleep, 4, Rgb(0.42f, 0.8f, 0.7f),
            Rgb(0.08f, 0.2f, 0.2f), Rgb(0.14f, 0.32f, 0.32f), Rgb(0.82f, 0.97f, 0.9f)),
        "SoulFysh" => new WeaponKit(EruptionBrew.Soul, WeaponAct.Pierce, 5, Rgb(0.88f, 0.85f, 0.56f),
            Rgb(0.2f, 0.16f, 0.08f), Rgb(0.34f, 0.28f, 0.14f), Rgb(0.98f, 0.97f, 0.84f)),
        "EmperorCrab" => new WeaponKit(EruptionBrew.Volley, WeaponAct.Twice, 6, Rgb(0.6f, 0.38f, 0.92f),
            Rgb(0.08f, 0.07f, 0.2f), Rgb(0.16f, 0.14f, 0.36f), Rgb(0.9f, 0.8f, 1f)),
        "KnowledgeDemon" => new WeaponKit(EruptionBrew.Lore, WeaponAct.Lore, 7, Rgb(0.93f, 0.74f, 0.2f),
            Rgb(0.16f, 0.1f, 0.04f), Rgb(0.3f, 0.2f, 0.08f), Rgb(1f, 0.96f, 0.68f)),
        "TheInsatiable" => new WeaponKit(EruptionBrew.Hunger, WeaponAct.Devour, 8, Rgb(0.3f, 0.56f, 0.9f),
            Rgb(0.05f, 0.1f, 0.24f), Rgb(0.1f, 0.2f, 0.42f), Rgb(0.96f, 0.6f, 0.18f)),
        _ => new WeaponKit(EruptionBrew.Ink, WeaponAct.Drench, 0, InkColours.Violet, InkColours.Black, InkColours.Body, InkColours.Sheen)
    };

    private static Color Rgb(float r, float g, float b) => new(r, g, b);
}
