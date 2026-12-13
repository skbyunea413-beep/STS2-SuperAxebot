using Godot;

namespace SuperAxebot.SuperAxebotCode.Workshop.View;

// Everything in this folder uses the Godot engine only, never the game's own classes, so the same files run
// inside the game and in the stand-alone preview project (tools/workshop_preview).

/// <summary>One arm as the workshop screen shows it.</summary>
public sealed class WorkshopPart
{
    /// <summary>Stable name the game side recognises the part by. Empty for a limb's own basic arm.</summary>
    public required string Id { get; init; }
    public required string Name { get; init; }

    /// <summary>BBCode text; the game side has already turned the game's own tags into plain colour tags.</summary>
    public required string Description { get; init; }

    /// <summary>Index into <see cref="AxebotRig.Limbs"/>: which shoulder the arm plugs into.</summary>
    public required int Slot { get; init; }

    /// <summary>The piece worn in place of the limb's own weapon head; null for the basic arm.</summary>
    public AxebotRig.Graft? Graft { get; init; }

    /// <summary>The arm the Axebot is built with. It gives nothing and is always owned.</summary>
    public bool IsBasic { get; init; }

    /// <summary>Marks an arm that arrived this visit.</summary>
    public bool IsNew { get; init; }
}

/// <summary>A head the Axebot can wear, as the workshop screen shows it.</summary>
public sealed class WorkshopHead
{
    /// <summary>Stable name the game side recognises the head by. Empty for the Axebot's own head.</summary>
    public required string Id { get; init; }
    public required string Name { get; init; }

    /// <summary>The card worn on the body (see <see cref="HeadMount"/>); null for the Axebot's own head.</summary>
    public Texture2D? Card { get; init; }

    /// <summary>A small picture of the head alone, for the list.</summary>
    public Texture2D? Icon { get; init; }
    public DollSkin? Costume { get; init; }
    public bool Locked { get; init; }
}

/// <summary>What is docked and what is lying in storage. The screen edits this in place; the game side reads
/// it back when the screen closes.</summary>
public sealed class WorkshopState
{
    /// <summary>One arm per shoulder; a shoulder is never left empty.</summary>
    public required WorkshopPart[] Installed { get; init; }

    /// <summary>Every owned arm that is not docked, basic arms included.</summary>
    public List<WorkshopPart> Inventory { get; } = [];

    /// <summary>Each shoulder's basic arm, docked or not.</summary>
    public required WorkshopPart[] Basics { get; init; }

    /// <summary>The colours the Axebot is painted in.</summary>
    public PaintJob Paint { get; } = new();

    /// <summary>Every head there is to choose from, the Axebot's own first.</summary>
    public List<WorkshopHead> Heads { get; } = [];

    /// <summary>The <see cref="WorkshopHead.Id"/> of the head worn; empty for the Axebot's own.</summary>
    public string Head { get; set; } = "";
    public List<WorkshopHead> Skins { get; } = [];
    public string Skin { get; set; } = "";
}

/// <summary>The pages of the workshop screen.</summary>
public enum WorkshopTab
{
    /// <summary>Swapping arms.</summary>
    Parts,

    /// <summary>Choosing a head.</summary>
    Heads,

    /// <summary>Choosing colours.</summary>
    Paint,
    Skins
}

/// <summary>All wording on the screen, so the screen itself knows no language.</summary>
public sealed class WorkshopTexts
{
    public string Title { get; init; } = "Modify";
    public string Help { get; init; } = "Click an arm in storage to dock it.";
    public string InventoryEmpty { get; init; } = "Storage is empty.";
    public string Done { get; init; } = "Done";
    public string DockPending { get; init; } = "Docking";
    public string DetachHint { get; init; } = "Click to put the basic arm back";
    public string NewBadge { get; init; } = "NEW";

    public string TabParts { get; init; } = "Parts";
    public string TabHeads { get; init; } = "Head";
    public string TabSkins { get; init; } = "Skins";
    public string SkinsHelp { get; init; } = "Find costumes in the Abandoned Doll Shop.";
    public string TabPaint { get; init; } = "Paint";
    public string HeadsHelp { get; init; } = "Click a head to wear it.";
    public string PaintHelp { get; init; } = "Drag a bar to turn a colour round the colour wheel.";

    /// <summary>The armour, while one colour covers all of it.</summary>
    public string PaintOuter { get; init; } = "Armour";

    /// <summary>The glow from inside.</summary>
    public string PaintInner { get; init; } = "Inner glow";

    /// <summary>The switch that gives head, arms and legs a colour of their own.</summary>
    public string PaintDetail { get; init; } = "Paint each piece";

    /// <summary>What the armour bar is called while the pieces have their own colours.</summary>
    public string PaintBody { get; init; } = "Body";
    public string PaintHead { get; init; } = "Head";
    public string PaintArms { get; init; } = "Arms";
    public string PaintLegs { get; init; } = "Legs";
    public string PaintReset { get; init; } = "Factory colours";

    /// <summary>One per limb, e.g. "Axe arm".</summary>
    public string[] SlotNames { get; init; } = ["Axe arm", "Hammer arm"];

    /// <summary>One per limb: which card the limb's arm powers up, e.g. "Strike".</summary>
    public string[] SlotRoles { get; init; } = ["Strike", "Defend"];
}

/// <summary>Sounds the screen asks for; the game side decides what to play.</summary>
public enum WorkshopSound
{
    Hover,

    /// <summary>The arm comes off its shoulder.</summary>
    Detach,

    /// <summary>A short burst of electricity; asked for again and again, louder, as an arm closes in.</summary>
    Crackle,

    /// <summary>The arm locks into its shoulder.</summary>
    Dock
}

/// <summary>The donor pieces: other bots' weapons, sized and turned to sit on the Axebot's arms.</summary>
public static class WorkshopGrafts
{
    /// <summary>The Stabbot's spike, on the axe arm.</summary>
    public static readonly AxebotRig.Graft StabbotSpike =
        new("stabbot/stabbot", "stabbot_spine_data.tres", ["stabby_r"], "stabby_r", 3.0f, -90f, Vector2.Zero);

    /// <summary>The Zapbot's prong, on the axe arm.</summary>
    public static readonly AxebotRig.Graft ZapbotProng =
        new("zapbot/zapbot", "zapbot_skel_data.tres", ["zappy_r", "zappy_glow_r"], "stabby_r", 2.6f, -90f, Vector2.Zero);

    /// <summary>The Guardbot's shield, on the hammer arm.</summary>
    public static readonly AxebotRig.Graft GuardbotShield =
        new("guardbot/guardbot", "guardbot_skel_data.tres", ["shield_r"], "rotor_r_2", 1.0f, 0f, Vector2.Zero);

    /// <summary>The Noisebot's speaker, on the hammer arm.</summary>
    public static readonly AxebotRig.Graft NoisebotSpeaker =
        new("noisebot/noisebot", "noisebot_skel_data.tres", ["SPEAKER"], "arm_base_r", 1.8f, 0f, Vector2.Zero);

    // The second batch: pieces of monsters that are not bots, for the plainer arms.

    /// <summary>The Mecha Knight's sword, on the axe arm.</summary>
    public static readonly AxebotRig.Graft KnightSword =
        new("mecha_knight/mecha_knight", "mecha_knight_skel_data.tres", ["sword", "sword tip"], "sword", 0.5f, 90f, Vector2.Zero);

    /// <summary>One of the Flail Knight's flails, on the axe arm.</summary>
    public static readonly AxebotRig.Graft KnightFlail =
        new("flail_knight/flailknight", "flail_knight_skel_data.tres",
            ["flail staff r", "chain 1 r", "ball 1 r", "chain 2 r", "ball 2 r"], "handle_r", 0.6f, 40f, Vector2.Zero);

    /// <summary>The Turret Operator's gun, on the axe arm.</summary>
    public static readonly AxebotRig.Graft TurretGun =
        new("turret_operator/turret_operator", "turret_operator_skel_data.tres",
            ["turret barrels back", "turret barrels", "turret", "orb", "big screw"], "turret", 0.9f, 180f, Vector2.Zero);

    /// <summary>The Punch Construct's fist, on the hammer arm.</summary>
    public static readonly AxebotRig.Graft ConstructFist =
        new("punch_construct/punch_construct", "punch_construct_skel_data.tres", ["top_hand"], "hand_f", 4.0f, 0f, new Vector2(127f, -225f));

    /// <summary>One of the Fabricator's grippers, on the hammer arm.</summary>
    public static readonly AxebotRig.Graft FabricatorGripper =
        new("fabricator/fabricator", "fabricator_skel_data.tres", ["top robo hand 1", "top robo hand 1b"], "claw_fr_a", 2.2f, 180f, new Vector2(175f, -26f));

    /// <summary>One of the Torch Head Amalgam's lanterns, on the hammer arm.</summary>
    public static readonly AxebotRig.Graft AmalgamLantern =
        new("torch_head_amalgam/torch_head_amalgam", "torch_head_amalgam_skel_data.tres",
            ["torch1 bottom", "torch 1 orb", "torch1 middle", "torch 1 front"], "torch_1", 1.6f, 90f, new Vector2(218f, -9f));

    // The third batch.

    /// <summary>The Crossbow Raider's crossbow, loaded, on the axe arm.</summary>
    public static readonly AxebotRig.Graft RaiderCrossbow =
        new("crossbow_ruby_raider/crossbow_ruby_raider", "crossbow_ruby_raider_skel_data.tres",
            ["crossbow", "arrow", "notch", "string_tight"], "weapon", 1.6f, 215f, new Vector2(40f, 0f));

    /// <summary>The Magi Knight's jousting pole, which it only draws while it charges, on the axe arm.</summary>
    public static readonly AxebotRig.Graft MagiLance =
        new("magi_knight/magi_knight", "magi_knight_skel_data.tres", ["jousting pole=jousting pole"], "VFX", 0.95f, 180f, new Vector2(-245f, 0f));

    /// <summary>The Hunter Killer's barbed tail, on the axe arm.</summary>
    public static readonly AxebotRig.Graft HunterTail =
        new("hunter_killer/hunterkiller", "hunter_killer_skel_data.tres", ["tail"], "tail", 1f, 0f, Vector2.Zero);

    /// <summary>The Magi Knight's bomb, which it only draws while it throws it, on the hammer arm.</summary>
    public static readonly AxebotRig.Graft MagiBomb =
        new("magi_knight/magi_knight", "magi_knight_skel_data.tres", ["bomb=bomb"], "VFX", 1.7f, 180f, Vector2.Zero);

    /// <summary>The Globe Head's globe, on the hammer arm.</summary>
    public static readonly AxebotRig.Graft GlobeHeadGlobe =
        new("globe_head/globe_head", "globe_head_skel_data.tres",
            ["back tubes", "orb", "orb center", "head zap short", "head zaps 0", "head zaps branched", "shine"], "head", 1.2f, 0f, Vector2.Zero);

    /// <summary>The Sewer Clam's shell, on the hammer arm.</summary>
    public static readonly AxebotRig.Graft ClamShell =
        new("sewer_clam/sewer_clam", "sewer_clam_skel_data.tres",
            ["mouth back", "bottom", "bottom_lips", "top", "top_lips"], "cog", 0.9f, 0f, Vector2.Zero);

    // The fourth batch.

    /// <summary>The Tracker Raider's boar's head, tusk first, on the axe arm.</summary>
    public static readonly AxebotRig.Graft BoarTusk =
        new("tracker_ruby_raider/ruby_raider_tracker", "tracker_ruby_raider.tres",
            ["boar_ear_back", "boar_head", "boar_ear_front", "boar_tusk", "boar_eye"], "b_head", 2.6f, 160f, new Vector2(330f, 0f), Flip: true);

    /// <summary>The Spectral Knight's sword, on the axe arm.</summary>
    public static readonly AxebotRig.Graft GhostSword =
        new("spectral_knight/spectral_knight", "spectral_knight_skel_data.tres", ["sword"], "sword", 1.3f, -60f, new Vector2(30f, 0f));

    /// <summary>The Axe Raider's axe, on the axe arm: an axe for an axe.</summary>
    public static readonly AxebotRig.Graft RaiderAxe =
        new("axe_ruby_raider/axe_ruby_raider", "axe_ruby_raider_skel_data.tres", ["axe"], "hand_l", 1.5f, 135f, new Vector2(390f, 200f));

    /// <summary>The Living Shield's shield, on the hammer arm.</summary>
    public static readonly AxebotRig.Graft LivingShield =
        new("living_shield/living_shield", "living_shield_skel_data.tres", ["shield bottom", "shield"], "shield_adjust", 0.65f, 0f, new Vector2(50f, 500f));

    /// <summary>The Cubex Construct, all of it, on the hammer arm.</summary>
    public static readonly AxebotRig.Graft CubexCube =
        new("cubex_construct/cubex_construct", "cubex_construct_skel_data.tres",
            ["bottom", "orb glow 3", "orb", "top", "eye"], "orb", 1.4f, 180f, new Vector2(80f, -170f), ["moss1", "circleeye"]);

    /// <summary>The Kaiser Crab's crushing claw (the Crusher), on the hammer arm.</summary>
    public static readonly AxebotRig.Graft CrabClaw =
        new("kaiser_crab/kaiser_crab", "kaiser_crab_skeleton_data.tres",
            ["arm_l_top", "claw_l_2", "claw_l_1"], "arm_lower", 0.6f, 180f, new Vector2(220f, 0f));
}
