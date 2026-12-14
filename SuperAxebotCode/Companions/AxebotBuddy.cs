using BaseLib.Abstracts;
using Godot;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Combat;
using SuperAxebot.SuperAxebotCode.Workshop;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Companions;

/// <summary>
/// The Axebot's mass-produced reserve companion (예비 잘라봇), summoned via the Stock (재고) keyword.
/// Absorbs unblocked attack damage just like Osty (via DieForYouPower) and uses the vanilla Axebot respawn clip.
/// </summary>
public sealed class AxebotBuddy : CustomMonsterModel
{
    public const string AttackSfxPath = "event:/sfx/enemy/enemy_attacks/axebot/axebot_attack";
    public const string RespawnSfxPath = "event:/sfx/enemy/enemy_attacks/axebot/axebot_buff";
    public const string DeathSfxPath = "event:/sfx/enemy/enemy_attacks/axebot/axebot_die";

    private static readonly string AxebotVisualsPath = SceneHelper.GetScenePath("creature_visuals/axebot");

    public override int MinInitialHp => 1;
    public override int MaxInitialHp => 1;

    public override string? CustomVisualPath => AxebotVisualsPath;
    public override string? CustomAttackSfx => AttackSfxPath;
    public override string? CustomCastSfx => RespawnSfxPath;
    public override string? CustomDeathSfx => DeathSfxPath;
    public override bool HasDeathSfx => true;

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        MoveState idle = new("NOTHING_MOVE", _ => Task.CompletedTask);
        idle.FollowUpState = idle;
        return new MonsterMoveStateMachine([idle], idle);
    }

    public override NCreatureVisuals? CreateCustomVisuals()
    {
        NCreatureVisuals visuals = PreloadManager.Cache.GetScene(AxebotVisualsPath)
            .Instantiate<NCreatureVisuals>(PackedScene.GenEditState.Disabled);
        Character.AxebotCharacter.EnsureFormVfxHolder(visuals);
        if ((visuals.GetNodeOrNull<Node2D>("Visuals") ?? visuals.GetNodeOrNull<Node2D>("%Visuals")) is { } body)
        {
            body.Scale = new Vector2(-body.Scale.X, body.Scale.Y);
            body.Position = new Vector2(-body.Position.X, body.Position.Y);
            // In co-op the reserve is dressed with its PetOwner in AxebotCombatGraftsPatch.
            if (!AppearanceSync.Active)
            {
                AxebotPainter? painter = PaintStore.Paint(body);
                if (!SkinStore.Wear(body, painter))
                {
                    HeadStore.Wear(body, painter?.HeadMaterial);
                }
            }
        }

        if ((visuals.GetNodeOrNull<Node2D>("CenterPos") ?? visuals.GetNodeOrNull<Node2D>("%CenterPos")) is { } center)
        {
            center.Position = new Vector2(-center.Position.X, center.Position.Y);
        }

        return visuals;
    }

    public override CreatureAnimator? SetupCustomAnimationStates(MegaSprite controller)
    {
        AnimState idle = new("idle_loop", isLooping: true);
        AnimState attack = new("attack") { NextState = idle };
        AnimState cast = new("sharpen") { NextState = idle };
        AnimState hurt = new("hurt") { NextState = idle };
        AnimState die = new("die");
        AnimState revive = new("respawn") { NextState = idle };

        CreatureAnimator animator = new(idle, controller);
        animator.AddAnyState("Idle", idle);
        animator.AddAnyState("Attack", attack);
        animator.AddAnyState("Cast", cast);
        animator.AddAnyState("Hit", hurt);
        animator.AddAnyState("Dead", die);
        animator.AddAnyState("Revive", revive);
        return animator;
    }
}
