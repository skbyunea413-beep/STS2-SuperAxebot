using BaseLib.Abstracts;
using BaseLib.Utils.NodeFactories;
using Godot;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Entities.Characters;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using SuperAxebot.SuperAxebotCode.Cards.Basic;
using SuperAxebot.SuperAxebotCode.Extensions;
using SuperAxebot.SuperAxebotCode.Moves;
using SuperAxebot.SuperAxebotCode.Relics;
using SuperAxebot.SuperAxebotCode.RestSite;
using SuperAxebot.SuperAxebotCode.Shop;
using SuperAxebot.SuperAxebotCode.Select;
using SuperAxebot.SuperAxebotCode.Workshop;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Character;

/// <summary>
/// The Axebot as a playable character. Its body is the vanilla Axebot monster rig, mirrored to face right.
/// Everything not overridden here (energy counter, ...) is
/// borrowed from the Ironclad through <see cref="PlaceholderCharacterModel"/> until the mod has its own.
/// </summary>
public class AxebotCharacter : PlaceholderCharacterModel
{
    public const string CharacterId = "SuperAxebot";

    /// <summary>Animation triggers beyond the standard Idle / Attack / Cast / Hit / Dead.</summary>
    public const string UppercutTrigger = "Uppercut";
    public const string RespawnTrigger = "Respawn";

    public static readonly Color Color = new("f0a030");

    private const string AxebotSfx = "event:/sfx/enemy/enemy_attacks/axebot/";
    private static readonly string AxebotVisualsPath = SceneHelper.GetScenePath("creature_visuals/axebot");

    public override Color NameColor => Color;
    public override CharacterGender Gender => CharacterGender.Neutral;
    public override int StartingHp => 75;
    public override Color EnergyLabelOutlineColor => new("5a3410ff");
    public override Color DialogueColor => new("4a2c0c");
    public override VfxColor SpeechBubbleColor => VfxColor.Orange;
    public override Color MapDrawingColor => Color;

    public override IEnumerable<CardModel> StartingDeck =>
    [
        ModelDb.Card<StrikeAxebot>(),
        ModelDb.Card<StrikeAxebot>(),
        ModelDb.Card<StrikeAxebot>(),
        ModelDb.Card<StrikeAxebot>(),
        ModelDb.Card<DefendAxebot>(),
        ModelDb.Card<DefendAxebot>(),
        ModelDb.Card<DefendAxebot>(),
        ModelDb.Card<DefendAxebot>(),
        ModelDb.Card<GreatEruptionCard>(),
        ModelDb.Card<ReserveDeploy>()
    ];

    public override IReadOnlyList<RelicModel> StartingRelics =>
    [
        ModelDb.Relic<SuperheatedFurnace>()
    ];

    public override CardPoolModel CardPool => ModelDb.CardPool<SuperAxebotCardPool>();
    public override RelicPoolModel RelicPool => ModelDb.RelicPool<SuperAxebotRelicPool>();
    public override PotionPoolModel PotionPool => ModelDb.PotionPool<SuperAxebotPotionPool>();

    // ---- Body: the vanilla Axebot scene, mirrored -------------------------------------------------------

    // Returning the vanilla scene path here makes the game preload it with the character's other assets.
    public override string CustomVisualPath => AxebotVisualsPath;

    public override NCreatureVisuals? CreateCustomVisuals()
    {
        NCreatureVisuals visuals = PreloadManager.Cache.GetScene(AxebotVisualsPath)
            .Instantiate<NCreatureVisuals>(PackedScene.GenEditState.Disabled);
        EnsureFormVfxHolder(visuals);
        FaceRight(visuals);
        // Multiplayer needs the owning player. Creature.CreateVisuals supplies it before the first frame.
        if (!AppearanceSync.Active &&
            (visuals.GetNodeOrNull<Node2D>("Visuals") ?? visuals.GetNodeOrNull<Node2D>("%Visuals")) is { } body)
        {
            // The colours, head, and arm graft mount chosen on the workshop screen, plus card move animations.
            AxebotPainter? painter = PaintStore.Paint(body);
            if (!SkinStore.Wear(body, painter))
            {
                HeadStore.Wear(body, painter?.HeadMaterial);
                ArmGraftMount.Attach(body, painter);
            }
            AxebotMoveCmd.Attach(body, painter?.BodyMaterial);
        }

        return visuals;
    }

    /// <summary>
    /// Adds a <c>%FormVfx</c> placeholder <see cref="Control"/> to the monster visuals scene so vanilla
    /// <see cref="NCreatureVisuals.AddFormVfx"/> and <see cref="NCreatureVisuals.RemoveFormVfx"/> (called on death)
    /// never throw <see cref="InvalidOperationException"/>.
    /// </summary>
    internal static void EnsureFormVfxHolder(NCreatureVisuals visuals)
    {
        if (visuals.GetNodeOrNull<Control>("%FormVfx") != null)
        {
            return;
        }

        Control holder = new()
        {
            Name = "FormVfx",
            UniqueNameInOwner = true,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        if (visuals.GetNodeOrNull<Node2D>("%CenterPos") is { } center)
        {
            holder.Position = center.Position;
        }

        visuals.AddChild(holder);
        holder.Owner = visuals;
    }

    /// <summary>The monster scene faces left. Mirror the Spine node (its smoke and spark emitters are its
    /// children, so they follow) and the markers that sit off-centre.</summary>
    private static void FaceRight(NCreatureVisuals visuals)
    {
        if ((visuals.GetNodeOrNull<Node2D>("Visuals") ?? visuals.GetNodeOrNull<Node2D>("%Visuals")) is { } body)
        {
            body.Scale = new Vector2(-body.Scale.X, body.Scale.Y);
            body.Position = new Vector2(-body.Position.X, body.Position.Y);
        }

        if ((visuals.GetNodeOrNull<Node2D>("CenterPos") ?? visuals.GetNodeOrNull<Node2D>("%CenterPos")) is { } center)
        {
            center.Position = new Vector2(-center.Position.X, center.Position.Y);
        }
    }

    public override CreatureAnimator? SetupCustomAnimationStates(MegaSprite controller)
    {
        AnimState idle = new("idle_loop", isLooping: true);
        AnimState attack = new("attack") { NextState = idle };
        AnimState uppercut = new("special") { NextState = idle };
        AnimState sharpen = new("sharpen") { NextState = idle };
        AnimState respawn = new("respawn") { NextState = idle };
        AnimState hurt = new("hurt") { NextState = idle };
        AnimState die = new("die");

        CreatureAnimator animator = new(idle, controller);
        animator.AddAnyState("Idle", idle);
        animator.AddAnyState("Relaxed", idle);
        animator.AddAnyState("Attack", attack);
        animator.AddAnyState("Cast", sharpen);
        animator.AddAnyState("PowerUp", sharpen);
        animator.AddAnyState("Hit", hurt);
        animator.AddAnyState("Dead", die);
        animator.AddAnyState(UppercutTrigger, uppercut);
        animator.AddAnyState(RespawnTrigger, respawn);
        return animator;
    }

    public override float DeathAnimTime => 2.15f;

    // ---- Sound: the Axebot's own vanilla events ---------------------------------------------------------

    public override string CustomAttackSfx => AxebotSfx + "axebot_attack";
    public override string CustomCastSfx => AxebotSfx + "axebot_buff";
    public override string CustomDeathSfx => AxebotSfx + "axebot_die";
    public override string CharacterSelectSfx => AxebotSfx + "axebot_buff";

    // ---- Small UI pieces -------------------------------------------------------------------------------

    public override Control CustomIcon
    {
        get
        {
            var icon = NodeFactory<Control>.CreateFromResource(CustomIconTexturePath);
            icon.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            return icon;
        }
    }

    public override string CustomIconTexturePath => "character_icon_axebot.png".CharacterUiPath();
    // Only the marks the game needs; RestSiteSeat puts the sitting Axebot into it.
    public override string CustomRestSiteAnimPath => RestSiteSeat.ScenePath;
    // Only a mark to know it by; ShopStand puts the browsing Axebot into it.
    public override string CustomMerchantAnimPath => ShopStand.ScenePath;
    // The relic contest of a multiplayer run: the hammer arm, whatever is thrown. Nobody can tell which.
    public override string CustomArmPointingTexturePath => HandPath;
    public override string CustomArmRockTexturePath => HandPath;
    public override string CustomArmPaperTexturePath => HandPath;
    public override string CustomArmScissorsTexturePath => HandPath;
    private static string HandPath => "hand_axebot.png".CharacterUiPath();
    // An empty box; SelectBackground puts the show into it.
    public override string CustomCharacterSelectBg => SelectBackground.ScenePath;
    public override string CustomCharacterSelectIconPath => "char_select_axebot.png".CharacterUiPath();
    public override string CustomCharacterSelectLockedIconPath => "char_select_axebot_locked.png".CharacterUiPath();
    public override string CustomMapMarkerPath => "map_marker_axebot.png".CharacterUiPath();
}
