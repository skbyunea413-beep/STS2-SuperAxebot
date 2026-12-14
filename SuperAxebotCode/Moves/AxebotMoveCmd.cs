using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using SuperAxebot.SuperAxebotCode.Character;
using SuperAxebot.SuperAxebotCode.Discs;
using SuperAxebot.SuperAxebotCode.Extensions;
using SuperAxebot.SuperAxebotCode.Moves.View;
using SuperAxebot.SuperAxebotCode.Relics;
using SuperAxebot.SuperAxebotCode.Workshop;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Moves;

/// <summary>
/// The Axebot's own moves, for cards to call. A move is only the show: it deals no damage and changes nothing
/// in the fight. A card plays the move, which returns at the moment the blow should land, and then does
/// whatever the card does:
/// <code>
/// await AxebotMoveCmd.GreatEruption(Owner.Creature, cardPlay.Target);
/// await DamageCmd.Attack(...).FromCard(this, cardPlay).Targeting(cardPlay.Target).Execute(choiceContext);
/// </code>
/// The moves themselves live in <see cref="View"/> and use the engine only.
/// </summary>
public static class AxebotMoveCmd
{
    private const string HatchDoorPicture = "moves/hatch_door.png";
    private const string SynchroFacesPicture = "moves/synchro_faces.png";
    private const string SynchroKickPicture = "moves/synchro_kick.png";
    private const string GoldenHammerPicture = "moves/golden_hammer.png";

    // Borrowed from the game until the mod has sounds of its own.
    private const string ForgeSfx = "event:/sfx/characters/regent/regent_forge";
    private const string UnlockSfx = "event:/sfx/ui/timeline/ui_timeline_unlock";
    private const string BuildUpSfx = "event:/sfx/enemy/enemy_attacks/axebot/axebot_buff";
    private const string GushSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_flamethrower";
    private const string BurstSfx = "event:/sfx/characters/attack_fire";
    private const string SpinSfx = "event:/sfx/enemy/enemy_attacks/axebot/axebot_attack_spin";
    private const string DashSfx = "event:/sfx/enemy/enemy_attacks/sludge_spinner/sludge_spinner_attack_dash";
    private const string BoomSfx = "event:/sfx/enemy/enemy_attacks/magi_knight/magi_knight_attack_bomb";
    private const string BarrierUpSfx = "event:/sfx/enemy/enemy_attacks/magi_knight/magi_knight_cast_shield";
    private const string BarrierHitSfx = "event:/sfx/block_hit";
    private const string BarrierBreakSfx = "event:/sfx/block_break";

    private const float FastModeSpeed = 1.5f;
    private const float MaxCatchUpSpeed = 6f;

    // Last AxebotMoves instance that started an act move, used by parameterless follow-up waits
    // (RocketPunchSmash, DrillBreakBlast, TruckRushHome, BuddyGulpDone) to stay speed-synced.
    private static AxebotMoves? _activeMoves;

    /// <summary>
    /// True when the game's Fast Mode is Instant (or non-interactive): <see cref="Cmd.Wait"/> returns immediately,
    /// so custom attack/skill animations are skipped rather than playing seconds behind damage.
    /// </summary>
    private static bool IsInstantMode =>
        NonInteractiveMode.IsActive
        || SaveManager.Instance?.PrefsSave?.FastMode == FastModeType.Instant;

    /// <summary>
    /// Base playback speed for custom moves: 1.0x in Normal mode, 1.5x in Fast mode.
    /// Engine.TimeScale multipliers already scale both <see cref="Cmd.Wait"/> and Spine process delta equally.
    /// </summary>
    private static float BaseMoveSpeed() =>
        SaveManager.Instance?.PrefsSave?.FastMode == FastModeType.Fast ? FastModeSpeed : 1f;

    /// <summary>
    /// Waits <paramref name="moveSeconds"/> of move time scaled by <see cref="AxebotMoves.SpeedScale"/>.
    /// If an external speed/skip mod cuts <see cref="Cmd.Wait"/> short or skips it while combat is still active,
    /// stops or accelerates the running move so animations never lag behind damage.
    /// </summary>
    private static async Task WaitMove(AxebotMoves? moves, float moveSeconds, bool allowSkipStop = true)
    {
        if (moveSeconds <= 0f)
        {
            return;
        }

        if (IsInstantMode)
        {
            if (allowSkipStop)
            {
                moves?.StopAll();
            }

            return;
        }

        float speed = moves != null ? Mathf.Max(moves.SpeedScale, BaseMoveSpeed()) : BaseMoveSpeed();
        if (moves != null)
        {
            moves.SpeedScale = speed;
            _activeMoves = moves;
        }

        float before = moves?.Elapsed ?? 0f;
        await Cmd.Wait(moveSeconds / speed);

        if (moves == null || (!moves.Busy && !moves.BlackHoleLook.On) || CombatManager.Instance.IsEnding)
        {
            return;
        }

        float progressed = (moves.Elapsed - before) * speed;
        if (moveSeconds >= 0.2f && progressed < moveSeconds * 0.15f)
        {
            if (allowSkipStop)
            {
                moves.StopAll();
            }
            else
            {
                moves.SpeedScale = MaxCatchUpSpeed;
            }
        }
        else if (moveSeconds >= 0.2f && progressed < moveSeconds * 0.72f)
        {
            float ratio = moveSeconds / Mathf.Max(progressed, 0.05f);
            moves.SpeedScale = Mathf.Clamp(speed * ratio, speed, MaxCatchUpSpeed);
        }
    }

    // Shuffle all entrances once per cycle, independently of combat and map RNG.
    private sealed class Arrivals
    {
        private readonly BuddyArrival.Kind[] _bag = Enum.GetValues<BuddyArrival.Kind>();
        private int _at;
        private BuddyArrival.Kind? _last;

        public BuddyArrival.Kind Next()
        {
            if (_at == 0)
            {
                System.Random.Shared.Shuffle(_bag);
                if (_bag[0] == _last) (_bag[0], _bag[1]) = (_bag[1], _bag[0]);
            }
            var next = _bag[_at];
            _at = (_at + 1) % _bag.Length;
            _last = next;
            return next;
        }
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Player, Arrivals> Entrances = new();

    internal static BuddyArrival.Kind NextArrival(Player player, Node2D? body)
    {
        if (body == null || IsInstantMode) return BuddyArrival.Kind.Vanilla;
        BuddyArrival.Settle(body);
        MovesOf(player.Creature)?.CancelDuet();
        return Entrances.GetValue(player, _ => new Arrivals()).Next();
    }

    internal static bool Arrive(Creature buddy, BuddyArrival.Kind kind)
    {
        if (kind == BuddyArrival.Kind.Vanilla || IsInstantMode ||
            NCombatRoom.Instance?.GetCreatureNode(buddy) is not { Body: { } body } node) return false;
        try
        {
            node.SetAnimationTrigger("Idle");
            return BuddyArrival.Play(body, kind, BaseMoveSpeed(), beat =>
            {
                switch (beat)
                {
                    case "slam":
                        SfxCmd.Play("event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_heavy_attack");
                        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Short);
                        break;
                    case "touch":
                        SfxCmd.Play(BarrierHitSfx, 0.65f);
                        break;
                    case "open":
                        SfxCmd.Play("event:/sfx/ui/enchant_shimmer");
                        break;
                    case "zip":
                        SfxCmd.Play(DashSfx, 0.32f);
                        break;
                    case "snap":
                        SfxCmd.Play(DashSfx, 0.66f);
                        break;
                    case "canopy":
                        SfxCmd.Play(DashSfx, 0.5f);
                        break;
                }
            });
        }
        catch (Exception e)
        {
            BuddyArrival.Settle(body);
            MainFile.Logger.Warn($"Stock entrance unavailable: {e.Message}");
            return false;
        }
    }

    // One visual-only roll per completed card. Never touch the run RNG or queue a combat action.
    internal static void AfterAction(Player player)
    {
        Creature hero = player.Creature;
        if (IsInstantMode || hero.CombatState is not { } state || MovesOf(hero) is not { } moves) return;
        moves.CancelDuet();
        if (Commands.StockCmd.GetAliveBuddy(player) is not { } buddy || System.Random.Shared.Next(3) != 0
            || NCombatRoom.Instance?.GetCreatureNode(buddy)?.Body is not { } partner) return;

        int round = state.RoundNumber;
        CombatManager combat = CombatManager.Instance;
        moves.InviteDuet(partner,
            () => combat.IsInProgress && !combat.IsOverOrEnding && hero.CombatState == state
                && state.RoundNumber == round && combat.IsPartOfPlayerTurn(player)
                && !combat.EndingPlayerTurnPhaseOne && !combat.EndingPlayerTurnPhaseTwo
                && !combat.IsPlayerReadyToEndTurn(player) && !combat.PlayerActionsDisabled
                && hero.IsAlive && buddy.IsAlive && buddy.CombatState == state && buddy.PetOwner == player,
            () => !combat.IsPaused && RunManager.Instance.ActionExecutor is { IsRunning: false, IsPaused: false });
    }

    // CombatBegan is raised once, after both visuals are ready and before the opening banner.
    // The stock monster is in AxebotsNormal. Checking the monster also covers an elite variant
    // using that model without firing on a stock respawn, a companion or a second player.
    internal static void OnCombatBegan(CombatState state)
    {
        try
        {
            if (IsInstantMode || NCombatRoom.Instance is not { } room
                || !state.Players.Any(p => p.Character is AxebotCharacter)) return;

            Node2D[] rivals = state.Enemies
                .Where(e => e.Monster is MegaCrit.Sts2.Core.Models.Monsters.Axebot)
                .Select(e => room.GetCreatureNode(e)?.Body).OfType<Node2D>().ToArray();
            if (rivals.Length == 0) return;

            float speed = BaseMoveSpeed();
            bool paired = false;
            foreach (var player in state.Players)
            {
                if (player.Character is AxebotCharacter && room.GetCreatureNode(player.Creature)?.Body is { } body
                    && AxebotMoves.Of(body) is { Busy: false } moves)
                {
                    moves.PlayFaceoff(speed);
                    paired = true;
                }
            }
            if (paired)
            {
                foreach (Node2D rival in rivals) AxebotFaceoff.Beckon(rival, speed);
            }
        }
        catch (Exception exception)
        {
            MainFile.Logger.Warn($"Could not play the Axebot face-off: {exception.Message}");
        }
    }

    /// <summary>Gives the Axebot's body its moves. Called once, when the body is made.</summary>
    /// <param name="sprite">The SpineSprite showing the Axebot.</param>
    /// <param name="bodyPaint">The body's paint, from <see cref="PaintStore.Paint"/>.</param>
    public static void Attach(Node2D sprite, ShaderMaterial? bodyPaint)
    {
        try
        {
            string path = HatchDoorPicture.ImagePath();
            Texture2D? door = ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
            if (AxebotMoves.Attach(sprite, door, bodyPaint) is not { } moves)
            {
                return;
            }

            // Preload cut-in and golden-hammer textures at combat start to avoid first-use disk hitching.
            moves.SynchroKick.CutIn.SetPictures(Picture(SynchroFacesPicture), Picture(SynchroKickPicture));
            moves.GoldenHammerStrike.SetPicture(Picture(GoldenHammerPicture));

            moves.RocketPunch.Beat += beat =>
            {
                switch (beat)
                {
                    case "finish":
                        SfxCmd.Play(ForgeSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Short);
                        break;
                    // The lethal hit can finish combat before these last two beats.
                    // SfxCmd skips sounds while IsEnding, so play them on the game's mixer.
                    case "ring":
                        if (!NonInteractiveMode.IsActive) NAudioManager.Instance?.PlayOneShot(BoomSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.TooMuch, ShakeDuration.Normal);
                        break;
                    case "game":
                        if (!NonInteractiveMode.IsActive) NAudioManager.Instance?.PlayOneShot(UnlockSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
                        break;
                    case "launch":
                        SfxCmd.Play(BurstSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                        break;
                    case "punch":
                        NGame.Instance?.ScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
                        break;
                    case "smash":
                        SfxCmd.Play(SpinSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Normal);
                        break;
                    case "land":
                        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Normal);
                        break;
                }
            };

            moves.TruckRush.Beat += beat =>
            {
                switch (beat)
                {
                    case "crouch":
                        SfxCmd.Play(BuildUpSfx);
                        break;
                    case "split":
                        SfxCmd.Play(BurstSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                        break;
                    case "thud":
                        SfxCmd.Play(BarrierBreakSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
                        break;
                    case "clunk":
                    case "snap":
                        SfxCmd.Play(BarrierHitSfx);
                        break;
                    case "rev":
                        SfxCmd.Play(SpinSfx);
                        break;
                    case "go":
                        SfxCmd.Play(DashSfx);
                        break;
                    case "crash":
                        SfxCmd.Play(BoomSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Normal);
                        break;
                    case "whole":
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                        break;
                }
            };

            moves.DrillBreak.Beat += beat =>
            {
                switch (beat)
                {
                    case "spikes":
                        SfxCmd.Play(BuildUpSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                        break;
                    case "raise":
                        SfxCmd.Play(BarrierHitSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                        break;
                    case "sprout":
                        SfxCmd.Play(BurstSfx);
                        break;
                    case "swell":
                        SfxCmd.Play(SpinSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Normal);
                        break;
                    case "level":
                        NGame.Instance?.ScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
                        break;
                    case "dash":
                        SfxCmd.Play(DashSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
                        break;
                    case "contact":
                        SfxCmd.Play(SpinSfx);
                        break;
                    case "grind":
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                        break;
                    case "pierce":
                        SfxCmd.Play(BurstSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Short);
                        break;
                    case "flick":
                        SfxCmd.Play(DashSfx);
                        break;
                    case "blast":
                        SfxCmd.Play(BoomSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Short);
                        break;
                    case "land":
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                        break;
                }
            };

            moves.Barrier.Beat += beat =>
            {
                switch (beat)
                {
                    case "raise":
                        SfxCmd.Play(BarrierUpSfx);
                        break;
                    case "hit":
                        SfxCmd.Play(BarrierHitSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                        break;
                    case "break":
                        SfxCmd.Play(BarrierBreakSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Short);
                        break;
                }
            };

            moves.BuddyBarrage.Beat += beat =>
            {
                switch (beat)
                {
                    case "uppercut":
                        SfxCmd.Play(BoomSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Short);
                        break;
                    case "punch":
                        SfxCmd.Play(BarrierHitSfx);
                        break;
                    case "hit":
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                        break;
                    case "smash":
                        SfxCmd.Play(SpinSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
                        break;
                    case "crash":
                        SfxCmd.Play(BoomSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Normal);
                        break;
                }
            };

            moves.BuddyGulp.Beat += beat =>
            {
                switch (beat)
                {
                    case "open":
                        SfxCmd.Play(BurstSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                        break;
                    case "suck":
                        SfxCmd.Play(GushSfx);
                        break;
                    case "tug":
                        SfxCmd.Play(DashSfx);
                        break;
                    case "rip":
                        SfxCmd.Play(BarrierHitSfx);
                        break;
                    case "slam":
                        SfxCmd.Play(BarrierBreakSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
                        break;
                    case "burp":
                        SfxCmd.Play(BuildUpSfx);
                        break;
                }
            };

            moves.Roller.Beat += beat =>
            {
                switch (beat)
                {
                    case "jump":
                        SfxCmd.Play(BurstSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                        break;
                    case "drop":
                        SfxCmd.Play(DashSfx);
                        break;
                    case "impact":
                        SfxCmd.Play(BoomSfx);
                        SfxCmd.Play(BarrierBreakSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.TooMuch, ShakeDuration.Normal);
                        break;
                    case "clank":
                        SfxCmd.Play(BarrierHitSfx);
                        break;
                    case "roar":
                        SfxCmd.Play(GushSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
                        break;
                }
            };
            moves.GoldenHammerStrike.Beat += beat =>
            {
                switch (beat)
                {
                    case "raise":
                        SfxCmd.Play(DashSfx);
                        break;
                    case "call":
                        SfxCmd.Play(BarrierUpSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                        break;
                    case "ignite":
                        SfxCmd.Play(BurstSfx);
                        SfxCmd.Play(GushSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Medium, ShakeDuration.Normal);
                        break;
                    case "fall":
                        SfxCmd.Play(DashSfx);
                        break;
                    case "impact":
                        SfxCmd.Play(BoomSfx);
                        SfxCmd.Play(BarrierBreakSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.TooMuch, ShakeDuration.Normal);
                        break;
                    case "press":
                        SfxCmd.Play(BoomSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Short);
                        break;
                    case "small":
                        SfxCmd.Play(BarrierHitSfx);
                        break;
                }
            };

            moves.Flourish.Beat += beat =>
            {
                if (beat == "blow")
                {
                    SfxCmd.Play(GushSfx);
                    NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                }
            };

            moves.FinalOutput.Struck += last =>
            {
                SfxCmd.Play(last ? BarrierBreakSfx : BarrierHitSfx);
                if (last)
                {
                    NGame.Instance?.ScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
                }
            };

            moves.ScrapPouch.Beat += beat =>
            {
                switch (beat)
                {
                    case "open":
                        SfxCmd.Play(BurstSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                        break;
                    case "spin":
                        SfxCmd.Play(SpinSfx);
                        break;
                    case "hit":
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                        break;
                    case "slam":
                        SfxCmd.Play(BarrierHitSfx);
                        break;
                }
            };

            moves.MegatonStrike.Beat += beat =>
            {
                switch (beat)
                {
                    case "wind":
                        SfxCmd.Play(BuildUpSfx);
                        break;
                    case "dash":
                        SfxCmd.Play(DashSfx);
                        break;
                    case "impact":
                        SfxCmd.Play(BarrierBreakSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Short, 8f);
                        break;
                    case "wave":
                        SfxCmd.Play(BoomSfx);
                        SfxCmd.Play(BurstSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Short, 74f);
                        break;
                }
            };

            moves.SacrificeCannon.Beat += beat =>
            {
                switch (beat)
                {
                    case "open":
                        SfxCmd.Play(BurstSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                        break;
                    case "pull":
                        SfxCmd.Play(DashSfx);
                        break;
                    case "slam":
                        SfxCmd.Play(BarrierBreakSfx);
                        SfxCmd.Play(BuildUpSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
                        break;
                    case "fire":
                        SfxCmd.Play(BoomSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Short);
                        break;
                    case "pierce":
                        SfxCmd.Play(BarrierHitSfx);
                        break;
                    case "boom":
                        SfxCmd.Play(BoomSfx);
                        SfxCmd.Play(BurstSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.TooMuch, ShakeDuration.Normal);
                        break;
                    case "after":
                        SfxCmd.Play(BurstSfx);
                        break;
                    case "shut":
                        SfxCmd.Play(BarrierHitSfx);
                        break;
                }
            };

            moves.ArmoredCharge.Beat += beat =>
            {
                switch (beat)
                {
                    case "kick":
                        SfxCmd.Play(BarrierHitSfx, 0.9f);
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                        break;
                    case "launch":
                        SfxCmd.Play(DashSfx, 0.8f);
                        break;
                    case "hit":
                        SfxCmd.Play(BoomSfx);
                        SfxCmd.Play(BarrierBreakSfx, 0.68f);
                        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Short);
                        break;
                    case "bounce":
                        SfxCmd.Play(BarrierHitSfx, 0.72f);
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                        break;
                    case "roll":
                        SfxCmd.Play(BarrierHitSfx, 0.4f);
                        break;
                    case "plant":
                        SfxCmd.Play(ForgeSfx, 0.36f);
                        break;
                }
            };

            moves.SynchroKick.Beat += beat =>
            {
                switch (beat)
                {
                    case "leap":
                        SfxCmd.Play(DashSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                        break;
                    case "cut":
                        SfxCmd.Play(BuildUpSfx);
                        break;
                    case "kick":
                        SfxCmd.Play(SpinSfx);
                        break;
                    case "glint":
                        SfxCmd.Play(BarrierUpSfx);
                        break;
                    case "grind":
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                        break;
                    case "pierce":
                        SfxCmd.Play(DashSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Short);
                        break;
                    case "beyond":
                        SfxCmd.Play(BarrierHitSfx);
                        break;
                    case "boom":
                        SfxCmd.Play(BoomSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.TooMuch, ShakeDuration.Normal);
                        break;
                    case "hit":
                        SfxCmd.Play(BoomSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Normal);
                        break;
                    case "land":
                        SfxCmd.Play(BarrierHitSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                        break;
                }
            };

            moves.GrandEruption.Beat += beat =>
            {
                switch (beat)
                {
                    case "open":
                        SfxCmd.Play(BurstSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                        break;
                    case "fire":
                        SfxCmd.Play(GushSfx);
                        break;
                    case "hit":
                        SfxCmd.Play(BoomSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Short);
                        break;
                    case "slam":
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                        break;
                }
            };

            moves.BlackHoleLook.Beat += beat =>
            {
                switch (beat)
                {
                    case "open":
                        SfxCmd.Play(BuildUpSfx);
                        break;
                    case "pull":
                        SfxCmd.Play(BoomSfx);
                        SfxCmd.Play(BarrierHitSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Short, 76f);
                        break;
                    case "head":
                    case "arm":
                        SfxCmd.Play(BarrierHitSfx);
                        break;
                    case "shut":
                        SfxCmd.Play(BarrierBreakSfx);
                        break;
                    case "rise":
                        SfxCmd.Play(BoomSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
                        break;
                    case "arms":
                        SfxCmd.Play(DashSfx);
                        break;
                    case "guard":
                        SfxCmd.Play(BarrierUpSfx);
                        break;
                    case "reflect":
                        SfxCmd.Play(BurstSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
                        break;
                    case "hole":
                        SfxCmd.Play(BoomSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
                        break;
                    case "burst":
                        SfxCmd.Play(BarrierBreakSfx);
                        break;
                    case "gamma_gather":
                        SfxCmd.Play(BuildUpSfx);
                        break;
                    case "gamma_fire":
                        SfxCmd.Play(BoomSfx);
                        SfxCmd.Play(GushSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Normal);
                        break;
                    case "gamma_burst":
                        SfxCmd.Play(BurstSfx);
                        SfxCmd.Play(BarrierBreakSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
                        break;
                }
            };

            moves.AlloyAwakening.Beat += beat =>
            {
                switch (beat)
                {
                    case "gems":
                        SfxCmd.Play(BarrierUpSfx);
                        break;
                    case "gather":
                        SfxCmd.Play(BuildUpSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                        break;
                    case "flash":
                        SfxCmd.Play(BurstSfx);
                        SfxCmd.Play(BoomSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Normal);
                        break;
                }
            };

            moves.GreatEruption.Beat += beat =>
            {
                switch (beat)
                {
                    case "burst":
                        SfxCmd.Play(BurstSfx);
                        SfxCmd.Play(GushSfx);
                        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Normal);
                        break;
                    case "slam":
                        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
                        break;
                }
            };
        }
        catch (Exception exception)
        {
            // A move is a show: the character must appear even if it cannot be set up.
            MainFile.Logger.Warn($"Could not give the Axebot its moves: {exception.Message}");
        }
    }

    /// <summary>
    /// 대분화 (Great Eruption): arms thrown wide, the belly grate bangs open and the furnace empties itself at
    /// the target in the colour of the glow chosen on the paint page; with boss discs in the furnace, what
    /// each of them makes of it comes out instead, all together (벤텀's is ink: 잉크 대분화). Returns when the gush arrives
    /// (<see cref="View.GreatEruption.HitTime"/> seconds in); the Axebot finishes the move on its own.
    /// </summary>
    /// <param name="target">Who it is thrown at; null throws it straight ahead.</param>
    /// <param name="sweepTo">If given, the gush is carried along from the target to this one while it lasts
    /// (see <see cref="GreatEruptionAll"/>).</param>
    public static async Task GreatEruption(Creature owner, Creature? target = null, Creature? sweepTo = null)
    {
        NCombatRoom? room = NCombatRoom.Instance;
        if (room?.GetCreatureNode(owner)?.Body is not { } body || AxebotMoves.Of(body) is not { } moves)
        {
            // Not an Axebot body (or nothing on screen at all): the plain attack swing stands in.
            await CreatureCmd.TriggerAnim(owner, "Attack", 0.25f);
            return;
        }

        if (IsInstantMode)
        {
            moves.StopAll();
            return;
        }

        moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, PaintOf(owner).Inner));
        Vector2? aim = target == null ? null : room.GetCreatureNode(target)?.VfxSpawnPosition;
        SfxCmd.Play(BuildUpSfx);
        // Every disc in the furnace has its part in what comes out.
        EruptionBrew[] brews = owner.Player?.Relics.OfType<SuperheatedFurnace>().FirstOrDefault()?.OwnedDiscs
            .Select(disc => BrewLook.OfDisc(disc.ToString())).ToArray() ?? [];
        // The card plays the move once for each time it fires: a second straight after a first comes sooner.
        bool again = moves.GreatEruption.Playing;
        if (again && moves.GreatEruption.Clock < View.GreatEruption.DryTime)
        {
            // ...once the first has run dry.
            await WaitMove(moves, View.GreatEruption.DryTime - moves.GreatEruption.Clock);
            again = moves.GreatEruption.Playing;
        }

        Vector2? along = aim == null || sweepTo == null || sweepTo == target
            ? null
            : room.GetCreatureNode(sweepTo)?.VfxSpawnPosition;
        moves.PlayGreatEruption(aim, brews, along, again: again);
        if (again)
        {
            await WaitMove(moves, View.GreatEruption.HitTime - View.GreatEruption.AgainFrom);
            return;
        }

        await WaitMove(moves, View.GreatEruption.HitTime);
    }

    /// <summary>
    /// 대분화 at every enemy (a 대분화 that something has made hit them all): still the ordinary move, the gush
    /// thrown at the nearest enemy and carried along the row to the farthest. The beam
    /// (<see cref="GrandEruption"/>) is not for this: it is 대 분 화!'s alone (the user: "대 분 화 전용으로 하자.
    /// 그 외에는 그냥 모션을 쓰자"). Returns when the gush arrives, as <see cref="GreatEruption"/> does.
    /// </summary>
    public static Task GreatEruptionAll(Creature owner, IReadOnlyList<Creature> targets)
    {
        if (GammaRayLink.Playing(owner))
        {
            // 감마선 대분화 asks for this, as every 대분화 does; it has a show of its own.
            return GammaRay(owner, targets);
        }

        NCombatRoom? room = NCombatRoom.Instance;
        if (room?.GetCreatureNode(owner) is not { } self)
        {
            return GreatEruption(owner);
        }

        // Nearest first, by how far along the floor each stands from the Axebot.
        List<Creature> row = targets
            .Where(enemy => room.GetCreatureNode(enemy) != null)
            .OrderBy(enemy => Mathf.Abs(room.GetCreatureNode(enemy)!.VfxSpawnPosition.X - self.VfxSpawnPosition.X))
            .ToList();
        return row.Count == 0 ? GreatEruption(owner) : GreatEruption(owner, row[0], row[^1]);
    }

    /// <summary>
    /// 대 분 화! (the Ancient 대분화): the furnace charges, the grate bangs open and one beam as thick as the
    /// Axebot is tall goes through every enemy at once, blowing them all back along it for as long as it lasts
    /// (about a second); they are put back where they stood when it stops. Always in the colour of the glow
    /// chosen on the paint page, whatever discs are in the furnace. Returns when the beam reaches the enemies
    /// (<see cref="View.GrandEruption.HitTime"/> seconds in); the Axebot finishes the move on its own.
    /// Only the enemies' pictures are moved, not their health bars or their places in the fight.
    /// </summary>
    /// <param name="targets">Everyone it goes through. None fires it straight ahead.</param>
    public static async Task GrandEruption(Creature owner, IReadOnlyList<Creature> targets)
    {
        NCombatRoom? room = NCombatRoom.Instance;
        if (room?.GetCreatureNode(owner)?.Body is not { } body || AxebotMoves.Of(body) is not { } moves)
        {
            await CreatureCmd.TriggerAnim(owner, "Attack", 0.25f);
            return;
        }

        if (IsInstantMode)
        {
            moves.StopAll();
            return;
        }

        moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, PaintOf(owner).Inner));
        SfxCmd.Play(BuildUpSfx);
        // The card plays the move once for each time it fires: another straight after one comes sooner...
        bool again = moves.GrandEruption.Playing;
        if (again && moves.GrandEruption.Clock < View.GrandEruption.GoneTime)
        {
            // ...once the beam before it is gone.
            await WaitMove(moves, View.GrandEruption.GoneTime - moves.GrandEruption.Clock);
            again = moves.GrandEruption.Playing;
        }

        // Asked for after the wait: an enemy the beam before killed may be gone by now.
        List<NCreature> enemies = targets.Select(room.GetCreatureNode).OfType<NCreature>().ToList();
        moves.PlayGrandEruption(enemies.Select(enemy => enemy.VfxSpawnPosition).ToList(),
            enemies.Select(VictimBody).ToList(), again);
        await WaitMove(moves, again ? View.GrandEruption.HitTime - View.GrandEruption.AgainFrom : View.GrandEruption.HitTime);
    }

    /// <summary>
    /// 로켓 펀치 (Rocket Punch), first half: the hammer arm is fired at the target. Returns when the fist lands
    /// (<see cref="View.RocketPunch.PunchTime"/> seconds in). The move carries on by itself: lightning reels
    /// the arm in with the enemy on the end of it, and the axe arm's windmill knocks it into the sky, to come
    /// down on its own spot with a thud.
    /// A card that wants a second blow at that moment waits for it with <see cref="RocketPunchSmash"/>:
    /// <code>
    /// await AxebotMoveCmd.RocketPunch(Owner.Creature, cardPlay.Target);
    /// // ... the fist has landed: first hit
    /// await AxebotMoveCmd.RocketPunchSmash();
    /// // ... the spinning arm has landed: second hit
    /// </code>
    /// Only the enemy's picture is moved, not its health bar or its place in the fight, and it is put back
    /// exactly where it was.
    /// </summary>
    public static async Task RocketPunch(Creature owner, Creature? target)
    {
        NCombatRoom? room = NCombatRoom.Instance;
        if (room?.GetCreatureNode(owner)?.Body is not { } body || AxebotMoves.Of(body) is not { } moves)
        {
            await CreatureCmd.TriggerAnim(owner, "Attack", 0.25f);
            return;
        }

        if (IsInstantMode)
        {
            moves.StopAll();
            return;
        }

        moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, PaintOf(owner).Inner));
        NCreature? enemy = target == null ? null : room.GetCreatureNode(target);
        moves.PlayRocketPunch(enemy?.VfxSpawnPosition, VictimBody(enemy));
        await WaitMove(moves, View.RocketPunch.PunchTime);
    }

    internal static bool ArmRocketFinish(Creature owner) =>
        !IsInstantMode && MovesOf(owner) is { RocketPunch.Playing: true } moves &&
        NCombatRoom.Instance is { } room &&
        moves.RocketPunch.ArmFinish(room.BackCombatVfxContainer, room);

    internal static Task RocketExit(Creature owner) =>
        MovesOf(owner) is { RocketPunch.Finishing: true } moves
            ? WaitMove(moves, View.RocketPunch.ExitTime - moves.RocketPunch.Clock)
            : Task.CompletedTask;

    internal static async Task RocketHome(Creature owner, bool won)
    {
        if (MovesOf(owner) is not { RocketPunch.Finishing: true } moves) return;
        var punch = moves.RocketPunch;
        if (!won)
        {
            punch.Stop();
            return;
        }
        punch.ConfirmFinish();
        await Cmd.Wait((View.RocketPunch.FinishLength - punch.Clock) / Mathf.Max(moves.SpeedScale, 0.1f),
            ignoreCombatEnd: true);
    }

    /// <summary>The second half of <see cref="RocketPunch"/>: returns when the spinning arm lands. Call it
    /// straight after the first hit has been dealt.</summary>
    public static Task RocketPunchSmash() =>
        _activeMoves is { RocketPunch.Playing: true } moves
            ? WaitMove(moves, View.RocketPunch.SmashTime - View.RocketPunch.PunchTime)
            : Task.CompletedTask;

    /// <summary>After <see cref="RocketPunchSmash"/>: returns when the enemy, knocked into the sky, comes
    /// down on its spot again. Only for a card that wants something to happen at the thud.</summary>
    public static Task RocketPunchLanding() =>
        _activeMoves is { RocketPunch.Playing: true } moves
            ? WaitMove(moves, View.RocketPunch.LandTime - View.RocketPunch.SmashTime)
            : Task.CompletedTask;

    /// <summary>
    /// 드릴 돌파 (Drill Break), the big finish: drills burst out of the Axebot, it grows one bigger than itself
    /// on its axe arm, the light goes down, and it drives the thing clean through the target, which is left a
    /// black shape with a hole in it and then goes up in a blast; the Axebot hops back to its place. Returns
    /// when the drill goes through (<see cref="View.DrillBreak.PierceTime"/> seconds in); the blast comes
    /// later, and a card waits for it with <see cref="DrillBreakBlast"/>:
    /// <code>
    /// await AxebotMoveCmd.DrillBreak(Owner.Creature, cardPlay.Target);
    /// // ... the drill is through: a first hit, if the card has two
    /// await AxebotMoveCmd.DrillBreakBlast();
    /// // ... the blast: the big number
    /// </code>
    /// The Axebot's own picture is moved across the screen and put back; the enemy's is blackened and shaken
    /// and put back. About four seconds in all. (The drill grinds for a third of a second before
    /// it is through: <see cref="View.DrillBreak.ContactTime"/> is when that starts.)
    /// </summary>
    public static async Task DrillBreak(Creature owner, Creature? target)
    {
        NCombatRoom? room = NCombatRoom.Instance;
        if (room?.GetCreatureNode(owner)?.Body is not { } body || AxebotMoves.Of(body) is not { } moves)
        {
            await CreatureCmd.TriggerAnim(owner, "Attack", 0.25f);
            return;
        }

        if (IsInstantMode)
        {
            moves.StopAll();
            return;
        }

        moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, PaintOf(owner).Inner));
        PlaceBackdrop(room, moves.DrillBreak.Backdrop.Node);
        NCreature? enemy = target == null ? null : room.GetCreatureNode(target);
        moves.PlayDrillBreak(enemy?.VfxSpawnPosition, VictimBody(enemy));
        await WaitMove(moves, View.DrillBreak.PierceTime);
    }

    /// <summary>The second half of <see cref="DrillBreak"/>: returns at the blast.</summary>
    public static Task DrillBreakBlast() =>
        _activeMoves is { DrillBreak.Playing: true } moves
            ? WaitMove(moves, View.DrillBreak.BlastTime - View.DrillBreak.PierceTime)
            : Task.CompletedTask;

    /// <summary>
    /// 변신 돌진 (working name): the Axebot comes apart, crackling with lightning, as if for some grand combination,
    /// drops in a heap that is a badly built truck, charges the target, and breaks up on it; its parts lie
    /// about and then fly home one after another and snap back on. Returns at the blow
    /// (<see cref="View.TruckRush.ContactTime"/> seconds in); the Axebot is whole again after
    /// <see cref="View.TruckRush.Length"/>, which a card that must not go on before then waits for with
    /// <see cref="TruckRushHome"/>:
    /// <code>
    /// await AxebotMoveCmd.TruckRush(Owner.Creature, cardPlay.Target);
    /// // ... the truck has hit: the damage
    /// await AxebotMoveCmd.TruckRushHome();
    /// </code>
    /// The Axebot's picture never leaves its spot (its parts are copies, and the body is carried by its
    /// bones); the enemy's is knocked and put back.
    /// </summary>
    public static async Task TruckRush(Creature owner, Creature? target)
    {
        NCombatRoom? room = NCombatRoom.Instance;
        if (room?.GetCreatureNode(owner)?.Body is not { } body || AxebotMoves.Of(body) is not { } moves)
        {
            await CreatureCmd.TriggerAnim(owner, "Attack", 0.25f);
            return;
        }

        if (IsInstantMode)
        {
            moves.StopAll();
            return;
        }

        moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, PaintOf(owner).Inner));
        NCreature? enemy = target == null ? null : room.GetCreatureNode(target);
        moves.PlayTruckRush(enemy?.VfxSpawnPosition, VictimBody(enemy));
        await WaitMove(moves, View.TruckRush.ContactTime);
    }

    /// <summary>After <see cref="TruckRush"/>: returns when the Axebot has put itself together again.</summary>
    public static Task TruckRushHome() =>
        _activeMoves is { TruckRush.Playing: true } moves
            ? WaitMove(moves, View.TruckRush.Length - View.TruckRush.ContactTime)
            : Task.CompletedTask;

    private static Action<int, int, bool>? _barrageHits;
    private static BuddyBarrage? _barrageInPlay; // the move whose pieces set the pace of the card's hits
    private static int _barrageLanded; // how many of the blows in play have reached their enemies
    private static TaskCompletionSource? _barrageNext; // a card waiting for the next one

    /// <summary>
    /// 동료 난타 (working name): the Axebot hops in on its companion, sends it up in pieces with one uppercut,
    /// and boxes the pieces out of the air as they come down, each one at an enemy. Returns at the uppercut
    /// (<see cref="View.BuddyBarrage.UpperTime"/> seconds in), the moment the companion is no more:
    /// <code>
    /// await AxebotMoveCmd.BuddyBarrage(Owner.Creature, companion, enemies, plan, (enemy, last) => { ... });
    /// // ... the companion is in pieces: whatever that means for the card
    /// </code>
    /// Each blow's damage belongs to the moment its piece reaches the enemy, which a card waits for with
    /// <see cref="BuddyBarrageHit"/>, once for each blow in order:
    /// <code>
    /// for (int i = 0; i &lt; blows; i++)
    /// {
    ///     await AxebotMoveCmd.BuddyBarrageHit(Owner.Creature, i, blows);
    ///     // ... blow i has landed: its damage (with no attack animation of the game's: WithNoAttackerAnim)
    /// }
    /// </code>
    /// <paramref name="onHit"/> is called each time a piece reaches an enemy (true for the last and biggest
    /// one), for anything that needs no waiting. The first of them comes about
    /// <see cref="View.BuddyBarrage.FirstPunchTime"/> + 0.2 s in, the last about
    /// <see cref="View.BuddyBarrage.SmashTimeFor"/> + 0.15 s in, and the Axebot is home again after
    /// <see cref="View.BuddyBarrage.LengthFor"/>. The companion's picture is left hidden.
    /// </summary>
    /// <param name="plan">The enemy each punch's piece goes to, as places in <paramref name="enemies"/>; its
    /// length is the number of punches (at most <see cref="View.BuddyBarrage.MostBlows"/>). Null lets the move
    /// deal <see cref="View.BuddyBarrage.DefaultBlows"/> out at random, evenly: fine for a show, but a card
    /// whose result depends on it should pick with the game's own dice and pass the picks in.</param>
    public static async Task BuddyBarrage(Creature owner, Creature companion, IReadOnlyList<Creature> enemies,
        IReadOnlyList<int>? plan = null, Action<Creature, bool>? onHit = null)
    {
        NCombatRoom? room = NCombatRoom.Instance;
        NCreature? buddy = room?.GetCreatureNode(companion);
        if (room?.GetCreatureNode(owner)?.Body is not { } body || AxebotMoves.Of(body) is not { } moves
            || buddy == null || enemies.Count == 0)
        {
            await CreatureCmd.TriggerAnim(owner, "Attack", 0.25f);
            return;
        }

        if (IsInstantMode)
        {
            moves.StopAll();
            return;
        }

        // An enemy with no picture on screen is aimed at where the companion stands: nothing better is known.
        NCreature?[] nodes = enemies.Select(room.GetCreatureNode).ToArray();
        Vector2[] targets = nodes.Select(node => node?.VfxSpawnPosition ?? buddy.VfxSpawnPosition).ToArray();
        Node2D?[] victims = nodes.Select(VictimBody).ToArray();

        if (_barrageHits != null)
        {
            moves.BuddyBarrage.Struck -= _barrageHits;
        }

        _barrageLanded = 0;
        _barrageNext = null;
        _barrageHits = (_, enemy, last) =>
        {
            _barrageLanded++;
            onHit?.Invoke(enemies[enemy], last);
            TaskCompletionSource? waiting = _barrageNext;
            _barrageNext = null;
            waiting?.TrySetResult();
        };
        moves.BuddyBarrage.Struck += _barrageHits;
        moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, PaintOf(owner).Inner));
        await Settle(buddy.Body ?? (Node2D)buddy.Visuals);
        _barrageInPlay = moves.BuddyBarrage;
        moves.PlayBuddyBarrage(buddy.Body ?? (Node2D)buddy.Visuals, targets, victims, plan, room.CombatVfxContainer, buddy.VfxSpawnPosition);
        await WaitMove(moves, View.BuddyBarrage.UpperTime);
    }

    /// <summary>
    /// (The same goes for 고철 주머니, whose pieces land as close together: <see cref="ScrapPouchHit"/>.)
    /// The game rests after every hit it deals (0.2 s, 0.1 s in fast mode). The barrage's pieces land a few
    /// hundredths of a second apart, and a card that deals each one's damage as it lands
    /// (<see cref="BuddyBarrageHit"/>) was two seconds behind them by the tenth, still handing out damage
    /// after the Axebot was home. While the barrage plays, that one rest is left out: the pieces set the pace.
    /// </summary>
    [HarmonyPatch(typeof(Cmd), nameof(Cmd.CustomScaledWait))]
    private static class NoRestBetweenBarrageHits
    {
        private static bool Prefix(float fastSeconds, float standardSeconds, ref Task __result)
        {
            if ((_barrageInPlay is not { Playing: true } && _pouchInPlay is not { Playing: true }
                && _outputInPlay is not { Playing: true }) || !Mathf.IsEqualApprox(fastSeconds, 0.1f) || !Mathf.IsEqualApprox(standardSeconds, 0.2f))
            {
                return true;
            }

            __result = Task.CompletedTask;
            return false;
        }
    }

    /// <summary>How long a companion caught in the middle of something is given to finish it.</summary>
    private const float SettleFor = 0.16f;

    /// <summary>
    /// A companion is taken apart as it stands. One still arriving (its drop from the sky takes two seconds),
    /// or in the middle of its own attack, stood in mid-air, and was broken up there and its pieces thrown
    /// from there (seen by the user, 2026-12-05). So before a move that takes it apart, a companion in the
    /// middle of a clip that plays once is run on to the end of it, fast: it slams down, and then it is hit.
    /// </summary>
    private static async Task Settle(Node2D sprite)
    {
        try
        {
            BuddyArrival.Settle(sprite);
            if (SpineParts.Hurry(sprite, SettleFor) is { } settled)
            {
                await Cmd.Wait(SettleFor + 0.02f);
                settled();
            }
        }
        catch (Exception exception)
        {
            MainFile.Logger.Warn($"A companion could not be settled before its move: {exception.Message}");
        }
    }

    /// <summary>
    /// After <see cref="BuddyBarrage"/>: returns when the piece of blow number <paramref name="index"/> (0 the
    /// first) of <paramref name="blows"/> has reached its enemy, which is when its damage is due. At once if it
    /// already has, or if the move is not playing (nothing to wait for); and never much later than the blow
    /// is due, whatever becomes of the move, so a card cannot be left hanging on it.
    /// </summary>
    public static async Task BuddyBarrageHit(Creature owner, int index, int blows)
    {
        if (IsInstantMode || MovesOf(owner) is not { BuddyBarrage: { Playing: true } barrage } moves || _barrageLanded > index)
        {
            return;
        }

        // The continuation must not run inside the move's own frame, where the piece lands.
        TaskCompletionSource landed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _barrageNext = landed;
        float speed = Mathf.Max(moves.SpeedScale, BaseMoveSpeed());
        float latest = (View.BuddyBarrage.StrikeTimeFor(index, blows) + 0.3f - barrage.Clock) / speed;
        await Task.WhenAny(landed.Task, Cmd.Wait(latest));
        if (_barrageNext == landed)
        {
            _barrageNext = null;
        }
    }

    /// <summary>
    /// 동료 흡입 (working name): the belly grate bangs open, the furnace draws breath, and the companion is
    /// dragged in struggling, comes apart at the mouth and goes down it part by part, red hot; the grate
    /// slams, and the Axebot rubs its belly. Returns when the last of the companion is gone
    /// (<see cref="View.BuddyGulp.SwallowTime"/> seconds in); the belly is rubbed and the Axebot back in its
    /// stance after <see cref="View.BuddyGulp.Length"/>, which a card that must not go on before then waits
    /// for with <see cref="BuddyGulpDone"/>:
    /// <code>
    /// await AxebotMoveCmd.BuddyGulp(Owner.Creature, companion);
    /// // ... the companion is eaten: whatever that means for the card
    /// await AxebotMoveCmd.BuddyGulpDone();
    /// </code>
    /// The companion's picture is left hidden.
    /// </summary>
    public static async Task BuddyGulp(Creature owner, Creature companion)
    {
        NCombatRoom? room = NCombatRoom.Instance;
        NCreature? buddy = room?.GetCreatureNode(companion);
        if (room?.GetCreatureNode(owner)?.Body is not { } body || AxebotMoves.Of(body) is not { } moves || buddy == null)
        {
            await CreatureCmd.TriggerAnim(owner, "Attack", 0.25f);
            return;
        }

        if (IsInstantMode)
        {
            moves.StopAll();
            return;
        }

        moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, PaintOf(owner).Inner));
        await Settle(buddy.Body ?? (Node2D)buddy.Visuals);
        moves.PlayBuddyGulp(buddy.Body ?? (Node2D)buddy.Visuals, room.CombatVfxContainer);
        await WaitMove(moves, View.BuddyGulp.SwallowTime);
    }

    /// <summary>After <see cref="BuddyGulp"/>: returns when the belly has been rubbed.</summary>
    public static Task BuddyGulpDone() =>
        _activeMoves is { BuddyGulp.Playing: true } moves
            ? WaitMove(moves, View.BuddyGulp.Length - View.BuddyGulp.SwallowTime)
            : Task.CompletedTask;

    /// <summary>
    /// 메가톤 타격 returns at the lunging hit. The delayed shockwave is cosmetic.
    /// </summary>
    public static async Task MegatonStrike(Creature owner, Creature? target, IReadOnlyList<Creature>? everyone = null)
    {
        NCombatRoom? room = NCombatRoom.Instance;
        if (room?.GetCreatureNode(owner)?.Body is not { } body || AxebotMoves.Of(body) is not { } moves)
        {
            await CreatureCmd.TriggerAnim(owner, "Attack", 0.25f);
            return;
        }

        if (IsInstantMode)
        {
            moves.StopAll();
            return;
        }

        moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, PaintOf(owner).Inner));
        NCreature? enemy = target == null ? null : room.GetCreatureNode(target);
        Node2D?[] others = (everyone ?? []).Where(other => other != target).Select(other => VictimBody(room.GetCreatureNode(other))).ToArray();
        moves.PlayMegatonStrike(enemy?.VfxSpawnPosition, VictimBody(enemy), others, room.CombatVfxContainer);
        await WaitMove(moves, View.MegatonStrike.HitTime);
    }

    private static Action<int, bool>? _pouchHits;
    private static FinalOutputRush? _outputInPlay;

    /// <summary>Face the nearest opponent for the rush. The card still hits the whole row.</summary>
    public static AxebotMoves? BeginFinalOutput(Creature owner, IReadOnlyList<Creature> enemies, int count)
    {
        NCombatRoom? room = NCombatRoom.Instance;
        if (IsInstantMode || room?.GetCreatureNode(owner) is not { } self
            || self.Body is not { } body || AxebotMoves.Of(body) is not { } moves
            || enemies.Select(room.GetCreatureNode).OfType<NCreature>()
                .MinBy(node => Mathf.Abs(node.VfxSpawnPosition.X - self.VfxSpawnPosition.X)) is not { } nearest)
        {
            return null;
        }

        moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, PaintOf(owner).Inner));
        moves.PlayFinalOutput(nearest.VfxSpawnPosition, count);
        moves.SpeedScale = BaseMoveSpeed();
        _outputInPlay = moves.FinalOutput;
        return moves;
    }

    public static Task FinalOutputHit(AxebotMoves moves, int index) =>
        moves.FinalOutput.Playing
            ? WaitMove(moves, moves.FinalOutput.DamageTime(index) - moves.FinalOutput.Clock)
            : Task.CompletedTask;

    public static void EndFinalOutput(AxebotMoves moves, bool interrupted)
    {
        if (_outputInPlay == moves.FinalOutput)
        {
            _outputInPlay = null;
            if (interrupted) moves.FinalOutput.Stop();
        }
    }

    private static ScrapPouch? _pouchInPlay; // the move whose pieces set the pace of the card's hits
    private static int _pouchLanded; // how many of its pieces have reached the enemy
    private static TaskCompletionSource? _pouchNext; // a card waiting for the next one

    /// <summary>
    /// 고철 주머니: the belly grate bangs open and the Axebot digs scrap out of its furnace with both arms going
    /// round like windmills, flinging piece after piece at the enemy (and as many again anywhere at all).
    /// Returns at once: each blow's damage belongs to the moment its piece reaches the enemy, which the
    /// card's attack waits for before every hit with <see cref="ScrapPouchHit"/>:
    /// <code>
    /// await AxebotMoveCmd.ScrapPouch(Owner.Creature, cardPlay.Target, hits);
    /// int blow = 0;
    /// await DamageCmd.Attack(...).WithHitCount(hits).WithNoAttackerAnim()
    ///     .BeforeDamage(() => AxebotMoveCmd.ScrapPouchHit(Owner.Creature, blow++)).Execute(choiceContext);
    /// AxebotMoveCmd.ScrapPouchEnough(Owner.Creature);
    /// </code>
    /// The first piece lands <see cref="View.ScrapPouch.StrikeTimeFor"/>(0) seconds in, the rest a tenth of a
    /// second apart and quickening; the grate is shut and the Axebot back in its stance
    /// <see cref="View.ScrapPouch.LengthFor"/> seconds in, which nothing need wait for.
    /// </summary>
    /// <param name="count">How many pieces hit: the card's blows.</param>
    public static async Task ScrapPouch(Creature owner, Creature? target, int count)
    {
        NCombatRoom? room = NCombatRoom.Instance;
        if (room?.GetCreatureNode(owner)?.Body is not { } body || AxebotMoves.Of(body) is not { } moves)
        {
            await CreatureCmd.TriggerAnim(owner, "Attack", 0.25f);
            return;
        }

        if (IsInstantMode || count <= 0)
        {
            moves.StopAll();
            return;
        }

        if (_pouchHits != null)
        {
            moves.ScrapPouch.Struck -= _pouchHits;
        }

        _pouchLanded = 0;
        _pouchNext = null;
        _pouchHits = (_, _) =>
        {
            _pouchLanded++;
            TaskCompletionSource? waiting = _pouchNext;
            _pouchNext = null;
            waiting?.TrySetResult();
        };
        moves.ScrapPouch.Struck += _pouchHits;
        moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, PaintOf(owner).Inner));
        _pouchInPlay = null;
        moves.PlayScrapPouch(target == null ? null : room.GetCreatureNode(target)?.VfxSpawnPosition, count, room.CombatVfxContainer);
        // No wait here to set the move's speed by, so it is set here: faster in the game's fast mode.
        moves.SpeedScale = Mathf.Max(moves.SpeedScale, BaseMoveSpeed());
        _activeMoves = moves;
    }

    /// <summary>
    /// After <see cref="ScrapPouch"/>: returns when the piece of blow number <paramref name="index"/> (0 the
    /// first) has reached the enemy, which is when its damage is due. At once if it already has, or if the
    /// move is not playing (nothing to wait for); and never much later than the blow is due, whatever becomes
    /// of the move, so a card cannot be left hanging on it.
    /// </summary>
    public static async Task ScrapPouchHit(Creature owner, int index)
    {
        // From the first blow that is waited for here, the pieces set the pace: the game's own rest after each
        // hit is left out (NoRestBetweenBarrageHits). A card that never asks keeps the game's pace.
        _pouchInPlay = MovesOf(owner)?.ScrapPouch;
        if (IsInstantMode || MovesOf(owner) is not { ScrapPouch: { Playing: true } pouch } moves || _pouchLanded > index)
        {
            return;
        }

        // The continuation must not run inside the move's own frame, where the piece lands.
        TaskCompletionSource landed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _pouchNext = landed;
        float speed = Mathf.Max(moves.SpeedScale, BaseMoveSpeed());
        float latest = (View.ScrapPouch.StrikeTimeFor(index) + 0.3f - pouch.Clock) / speed;
        await Task.WhenAny(landed.Task, Cmd.Wait(Mathf.Max(latest, 0.01f)));
        if (_pouchNext == landed)
        {
            _pouchNext = null;
        }
    }

    /// <summary>After the last of the card's blows (or when the enemy went down before the last): nothing
    /// more is thrown, and the Axebot shuts its grate. See <see cref="ScrapPouch"/>.</summary>
    public static void ScrapPouchEnough(Creature owner) => MovesOf(owner)?.ScrapPouch.Enough();

    /// <summary>
    /// 황금 망치 타격: the hammer in the Axebot's raised hand is a golden one, a machine bigger than the
    /// Axebot with rocket engines on the back of its head; the rockets light, it is let go, and it comes
    /// down on them on the whole row of enemies, taking the Axebot along by its handle; the floor goes up in
    /// gold fire and the rockets drive it in once more. Returns as it lands
    /// (<see cref="View.GoldenHammerBlow.HitTime"/> seconds in), when the damage is due:
    /// <code>
    /// await AxebotMoveCmd.GoldenHammerStrike(Owner.Creature, CombatState.HittableEnemies.ToList());
    /// // ... the damage to everybody (with no attack animation of the game's)
    /// </code>
    /// The hammer goes and the Axebot hops back to its place on their own, done
    /// <see cref="View.GoldenHammerBlow.Length"/> seconds in; nothing need wait for that. The enemies'
    /// pictures are squashed or hopped, and put back.
    /// </summary>
    public static async Task GoldenHammerStrike(Creature owner, IReadOnlyList<Creature>? enemies = null, bool finish = false)
    {
        NCombatRoom? room = NCombatRoom.Instance;
        if (room?.GetCreatureNode(owner)?.Body is not { } body || AxebotMoves.Of(body) is not { } moves)
        {
            await CreatureCmd.TriggerAnim(owner, "Attack", 0.25f);
            return;
        }

        if (IsInstantMode)
        {
            moves.StopAll();
            return;
        }

        if (!moves.GoldenHammerStrike.HasPicture)
        {
            moves.GoldenHammerStrike.SetPicture(Picture(GoldenHammerPicture));
        }

        NCreature?[] nodes = (enemies ?? []).Select(room.GetCreatureNode).ToArray();
        Vector2[] targets = nodes.Where(node => node != null).Select(node => node!.VfxSpawnPosition).ToArray();
        Node2D?[] victims = nodes.Where(node => node != null).Select(VictimBody).ToArray();
        if (finish && targets.Length > 0 && Picture("moves/road_roller.svg") is { } roller)
        {
            moves.PlayRoller(roller, targets, room.CombatVfxContainer);
            await WaitMove(moves, RoadRollerFinish.HitTime);
            return;
        }
        moves.PlayGoldenHammerStrike(targets, victims, room.CombatVfxContainer);
        await WaitMove(moves, View.GoldenHammerBlow.HitTime);
    }

    internal static bool RollerPlaying(Creature owner) => MovesOf(owner)?.Roller.Playing == true;

    internal static async Task RollerHome(Creature owner)
    {
        if (MovesOf(owner) is not { Roller.Playing: true } moves) return;
        // A revive, damage redirection or a summoned replacement can invalidate a preview.
        if (!CombatManager.Instance.IsOverOrEnding || !owner.IsAlive)
        {
            moves.Roller.Stop();
            return;
        }
        // Default waits are skipped precisely when a victory pose is needed.
        await Cmd.Wait((RoadRollerFinish.Length - moves.Roller.Clock) / Mathf.Max(moves.SpeedScale, 0.1f),
            ignoreCombatEnd: true);
    }

    /// <summary>
    /// 동료 희생포: the companion is whipped in at the furnace mouth, the grate slams on it, the belly swells,
    /// and it is fired out again red hot, through every enemy in the line, to go up at the farthest; the ones
    /// it went through go up after it. Returns as it goes up (<see cref="View.SacrificeCannon.HitTime"/>
    /// seconds in), when the damage is due:
    /// <code>
    /// await AxebotMoveCmd.SacrificeCannon(Owner.Creature, companion, CombatState.HittableEnemies.ToList());
    /// // ... the companion is no more, and the damage to all (with no attack animation of the game's)
    /// </code>
    /// The Axebot skids home, shuts the grate and raises its axe to the fallen on its own, done
    /// <see cref="View.SacrificeCannon.Length"/> seconds in; nothing need wait for that. The companion's
    /// picture is left hidden; the enemies' are knocked and put back.
    /// </summary>
    public static async Task SacrificeCannon(Creature owner, Creature companion, IReadOnlyList<Creature> enemies)
    {
        NCombatRoom? room = NCombatRoom.Instance;
        NCreature? buddy = room?.GetCreatureNode(companion);
        if (room?.GetCreatureNode(owner)?.Body is not { } body || AxebotMoves.Of(body) is not { } moves || buddy == null)
        {
            await CreatureCmd.TriggerAnim(owner, "Attack", 0.25f);
            return;
        }

        if (IsInstantMode)
        {
            moves.StopAll();
            return;
        }

        NCreature?[] nodes = enemies.Select(room.GetCreatureNode).ToArray();
        Vector2[] targets = nodes.Where(node => node != null).Select(node => node!.VfxSpawnPosition).ToArray();
        Node2D?[] victims = nodes.Where(node => node != null).Select(VictimBody).ToArray();
        moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, PaintOf(owner).Inner));
        await Settle(buddy.Body ?? (Node2D)buddy.Visuals);
        moves.PlaySacrificeCannon(buddy.Body ?? (Node2D)buddy.Visuals, targets, victims, room.CombatVfxContainer);
        await WaitMove(moves, View.SacrificeCannon.HitTime);
    }

    /// <summary>
    /// 싱크로 킥 (Synchro Kick): the Axebot and its companion crouch and leap as one, out of the top of the
    /// screen, and come straight down on the target, feet first, side by side; then turn over backwards in the
    /// air and land where they stood. Returns when the kick lands; a card that must not go on before
    /// both are home waits for that with <see cref="SynchroKickHome"/>:
    /// <code>
    /// await AxebotMoveCmd.SynchroKick(Owner.Creature, StockCmd.GetAliveBuddy(Owner), cardPlay.Target);
    /// // ... the feet are on the enemy: the damage
    /// await AxebotMoveCmd.SynchroKickHome(Owner.Creature);
    /// </code>
    /// About 2.3 s in all, the blow 1.2 s in. Without a companion (<paramref name="companion"/> null) the
    /// Axebot kicks alone, the same way. The companion must not be given an animation of its own for the kick:
    /// it is moved by this.
    /// Both pictures are moved across the screen and put back; the enemy's is knocked and put back.
    /// </summary>
    /// <param name="finish">Say true when this kick is the blow that ends the enemy (only the card can know).
    /// It is played as the finish only if that enemy is also the last one standing (the user's wish: "적이
    /// 한명만 남았고 처형순간일때"; counted here); with others left it is an ordinary kick. Minions are not
    /// counted: they die with their master, so the kick that ends the master ends the fight ("하수인은 본체가
    /// 죽으면 다 죽으니까 피니쉬가 뜨게하자"). A kick that ends a minion is never the finish. The finish: while
    /// the two are out of sight above the screen the fight is covered by a close-up of the pair (their heads,
    /// then the kick coming at the viewer; with a companion only) and they come down out of the upper corner;
    /// then they drive the enemy along the floor, grinding, the view closing in on it (the whole screen's
    /// view, cards and all, put back as it blows up); go through it and land beyond it; and after a glint and
    /// three stark frames it blows up behind them, far bigger than in 드릴 브레이크, leaving them black against
    /// the blast. This returns as it blows up, about 1.9 s after the feet land: deal the damage then. About
    /// 5.6 s longer than an ordinary kick in all with a companion.</param>
    public static async Task SynchroKick(Creature owner, Creature? companion, Creature? target, bool finish = false)
    {
        NCombatRoom? room = NCombatRoom.Instance;
        if (room?.GetCreatureNode(owner)?.Body is not { } body || AxebotMoves.Of(body) is not { } moves)
        {
            await CreatureCmd.TriggerAnim(owner, "Attack", 0.25f);
            return;
        }

        if (IsInstantMode)
        {
            moves.StopAll();
            return;
        }

        moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, PaintOf(owner).Inner));
        NCreature? buddy = companion == null ? null : room.GetCreatureNode(companion);
        NCreature? enemy = target == null ? null : room.GetCreatureNode(target);
        // The finish is for the kick that ends the fight: nobody else may be left standing but minions (the
        // game's "secondary" enemies), which go when their master does.
        finish = finish && target is { IsPrimaryEnemy: true }
                 && target.CombatState?.Enemies.Count(other => other.IsAlive && other.IsPrimaryEnemy) == 1;
        if (finish && buddy != null)
        {
            SynchroCutIn cutIn = moves.SynchroKick.CutIn;
            if (!cutIn.Ready)
            {
                cutIn.SetPictures(Picture(SynchroFacesPicture), Picture(SynchroKickPicture));
            }
            PaintJob paint = PaintOf(owner);
            cutIn.SetPaint(paint.Outer, paint.Inner);
            PlaceCutIn(room, cutIn.Node);
        }

        if (finish)
        {
            PlaceBackdrop(room, moves.SynchroKick.Backdrop.Node);
        }

        BuddyArrival.Settle(buddy?.Body);
        moves.PlaySynchroKick(enemy?.VfxSpawnPosition, VictimBody(enemy),
            buddy == null ? null : buddy.Body ?? (Node2D)buddy.Visuals, room.CombatVfxContainer, finish);
        await WaitMove(moves, moves.SynchroKick.HitTime);
    }

    /// <summary>After <see cref="SynchroKick"/>: returns when the Axebot (and its companion) have landed
    /// where they stood.</summary>
    public static Task SynchroKickHome(Creature owner) =>
        MovesOf(owner) is { SynchroKick: { Playing: true } kick } moves
            ? WaitMove(moves, kick.Length - kick.HitTime)
            : Task.CompletedTask;

    /// <summary>Wait only until the shoulder lands. StockCmd resolves the hit while the pair recoil.</summary>
    public static async Task<AxebotMoves?> ArmoredCharge(Creature owner, Creature companion, Creature target)
    {
        NCombatRoom? room = NCombatRoom.Instance;
        if (room?.GetCreatureNode(owner)?.Body is not { } body || AxebotMoves.Of(body) is not { } moves
            || room.GetCreatureNode(companion)?.Body is not { } buddy || room.GetCreatureNode(target) is not { } enemy)
            return null;

        if (IsInstantMode)
        {
            moves.StopAll();
            return moves;
        }

        moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, PaintOf(owner).Inner));
        try
        {
            moves.PlayArmoredCharge(buddy, enemy.VfxSpawnPosition, room.CombatVfxContainer);
            await WaitMove(moves, ArmoredChargeMove.HitTime);
            return moves;
        }
        catch
        {
            moves.ArmoredCharge.Stop();
            throw;
        }
    }

    public static Task ArmoredChargeHome(AxebotMoves moves) =>
        moves.ArmoredCharge.Playing
            ? WaitMove(moves, ArmoredChargeMove.Length - moves.ArmoredCharge.Clock)
            : Task.CompletedTask;

    private static Texture2D? Picture(string name)
    {
        string path = name.ImagePath();
        return ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
    }

    /// <summary>Puts a move's close-up in front of the whole fight, cards and buttons included, covering the
    /// screen and a margin (the screen may be shaking).</summary>
    private const float CutInMargin = 80f;

    private static void PlaceCutIn(NCombatRoom room, Control cutIn)
    {
        if (cutIn.GetParent() != room)
        {
            cutIn.GetParent()?.RemoveChild(cutIn);
            room.AddChild(cutIn);
            cutIn.ZIndex = 200;
        }

        Transform2D toRoom = room.GetGlobalTransform().AffineInverse();
        Vector2 margin = new(CutInMargin, CutInMargin);
        Vector2 from = toRoom * -margin;
        Vector2 to = toRoom * (room.GetViewportRect().Size + margin);
        cutIn.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        cutIn.Position = from;
        cutIn.Size = to - from;
    }

    /// <summary>Puts a move's screen-wide backdrop on the game's layer for effects behind the creatures, sized
    /// to cover the whole screen and a margin whatever that layer's own place and scale.</summary>
    private static void PlaceBackdrop(NCombatRoom room, ColorRect backdrop)
    {
        Control layer = room.BackCombatVfxContainer;
        if (backdrop.GetParent() != layer)
        {
            backdrop.GetParent()?.RemoveChild(backdrop);
            layer.AddChild(backdrop);
        }

        Transform2D toLayer = layer.GetGlobalTransform().AffineInverse();
        Vector2 margin = new(600f, 600f);
        Vector2 from = toLayer * -margin;
        Vector2 to = toLayer * (layer.GetViewportRect().Size + margin);
        backdrop.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        backdrop.Position = from;
        backdrop.Size = to - from;
    }

    /// <summary>
    /// 배리어 (Barrier): the Axebot throws up a wall of light in front of itself, straight-edged rings running
    /// outward, in the colour of the glow chosen on the paint page. Returns when it snaps open
    /// (<see cref="View.Barrier.OpenTime"/> seconds in). It then stays, through other moves too, until whoever
    /// put it up says what became of it:
    /// <code>
    /// await AxebotMoveCmd.BarrierUp(Owner.Creature);          // the card
    /// AxebotMoveCmd.BarrierHit(owner, attacker);              // a blow it stopped: a ring runs across it
    /// AxebotMoveCmd.BarrierBreak(owner, attacker);            // a blow that was too much: it shatters
    /// AxebotMoveCmd.BarrierDown(owner);                       // nothing came, or its time is up: it fades
    /// </code>
    /// The last three do not wait and do nothing when no barrier is up, so they are safe to call from a power's
    /// hooks. What "stopped" and "too much" mean is for the card's designer (the block running out, a number
    /// of blows, ...).
    /// </summary>
    public static async Task BarrierUp(Creature owner)
    {
        if (MovesOf(owner) is not { } moves)
        {
            return;
        }

        moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, PaintOf(owner).Inner));
        moves.Barrier.Raise();
        if (IsInstantMode)
        {
            return;
        }

        await WaitMove(moves, View.Barrier.OpenTime, allowSkipStop: false);
    }

    /// <summary>See <see cref="BarrierUp"/>.</summary>
    /// <param name="attacker">Who struck, so the blow lands on the wall at its height; null for the middle.</param>
    public static void BarrierHit(Creature owner, Creature? attacker = null) =>
        MovesOf(owner)?.Barrier.Hit(Where(attacker));

    /// <summary>See <see cref="BarrierUp"/>.</summary>
    public static void BarrierBreak(Creature owner, Creature? attacker = null) =>
        MovesOf(owner)?.Barrier.Break(Where(attacker));

    /// <summary>See <see cref="BarrierUp"/>.</summary>
    public static void BarrierDown(Creature owner) => MovesOf(owner)?.Barrier.Lower();

    /// <summary>Whether this creature has a barrier standing in front of it right now.</summary>
    public static bool BarrierIsUp(Creature owner) => MovesOf(owner)?.Barrier.Up == true;

    /// <summary>
    /// 초합금 장갑 (Super Alloy): seven gems of seven colours come up round the Axebot and circle it, faster
    /// and faster, close in, and go off in a rainbow flash; a jagged golden blaze stands up round it, it throws
    /// a pose and is gold all over for a moment. Returns at the flash
    /// (<see cref="View.AlloyAwakening.FlashTime"/> seconds in), which is when the power should land;
    /// <see cref="AlloyAwakeningDone"/> waits out the rest. Without the Axebot's own body (another character
    /// playing the card) it returns at once.
    /// </summary>
    public static async Task AlloyAwakening(Creature owner)
    {
        if (MovesOf(owner) is not { } moves)
        {
            return;
        }

        if (IsInstantMode)
        {
            moves.StopAll();
            return;
        }

        moves.PlayAlloyAwakening();
        await WaitMove(moves, View.AlloyAwakening.FlashTime);
    }

    /// <summary>Waits until the pose after the flash has been held and let go. See <see cref="AlloyAwakening"/>.</summary>
    public static async Task AlloyAwakeningDone(Creature owner)
    {
        if (MovesOf(owner) is { AlloyAwakening.Playing: true } moves)
        {
            await WaitMove(moves, View.AlloyAwakening.Rest - View.AlloyAwakening.FlashTime);
        }
    }

    /// <summary>
    /// 블랙홀 형상 (Black Hole Form), the change: the belly grate bangs open on a black hole, the Axebot's head
    /// and arms are dragged down into it, a black hole comes up where the head was and two great arms of dust
    /// and fire shoot out of it. It stays like that for the rest of the fight. Returns as the hole comes up
    /// (<see cref="View.BlackHoleLook.RiseTime"/> seconds in), which is when the power should land;
    /// <see cref="BlackHoleFormDone"/> waits for the arms. Returns false at once, having played nothing, if the
    /// form is on already or the body is not the Axebot's own.
    /// </summary>
    public static async Task<bool> BlackHoleForm(Creature owner)
    {
        if (MovesOf(owner) is not { } moves || moves.BlackHoleLook.On)
        {
            return false;
        }

        moves.StopAll();
        if (IsInstantMode)
        {
            moves.BlackHoleLook.Enter(change: false);
            return false;
        }

        int shake = SaveManager.Instance?.PrefsSave?.ScreenShakeOptionIndex ?? 2;
        moves.BlackHoleLook.ShockMotion = Mathf.Clamp(NScreenshakePaginator.GetShakeMultiplier(shake), 0f, 1f);
        moves.BlackHoleLook.Enter();
        await WaitMove(moves, View.BlackHoleLook.RiseTime, allowSkipStop: false);
        return true;
    }

    /// <summary>After <see cref="BlackHoleForm"/> has returned true: waits until the arms are out and the
    /// hands open.</summary>
    public static async Task BlackHoleFormDone(Creature owner)
    {
        if (MovesOf(owner) is { BlackHoleLook.On: true } moves)
        {
            await WaitMove(moves, View.BlackHoleLook.ArmsTime + 0.75f - View.BlackHoleLook.RiseTime, allowSkipStop: false);
        }
    }

    /// <summary>
    /// 블랙홀 타격 (Black Hole Strike): the form's two hands clench; a black hole pops out at the middle of each
    /// enemy, grows, and bursts softly into black pieces. It is a plain strike, played often, so the card is
    /// not kept waiting for the show (the user, 2026-12-06): this returns as the holes pop out
    /// (<see cref="View.BlackHoleLook.StrikeHoleTime"/> seconds in, a tenth of a second),
    /// which is when the damage should land; the holes grow and burst by themselves after that, and another
    /// strike played meanwhile adds its own without cutting these short. If
    /// the form's look is somehow not on (a fight picked up again half way), it is put on first, without the
    /// change. Only the enemies' pictures are shaken, not their health bars or their places in the fight.
    /// </summary>
    public static async Task BlackHoleStrike(Creature owner, IReadOnlyList<Creature> targets)
    {
        NCombatRoom? room = NCombatRoom.Instance;
        if (room?.GetCreatureNode(owner)?.Body is not { } body || AxebotMoves.Of(body) is not { } moves)
        {
            return;
        }

        if (IsInstantMode)
        {
            if (!moves.BlackHoleLook.On)
            {
                moves.BlackHoleLook.Enter(change: false);
            }

            moves.StopAll();
            return;
        }

        if (!moves.BlackHoleLook.On)
        {
            moves.BlackHoleLook.Enter(change: false);
            await WaitMove(moves, View.BlackHoleLook.Length - View.BlackHoleLook.RiseTime - 0.35f, allowSkipStop: false);
        }

        // Asked for after the wait: who stands where may have changed.
        List<NCreature> enemies = targets.Select(room.GetCreatureNode).OfType<NCreature>().ToList();
        if (enemies.Count == 0)
        {
            return;
        }

        moves.PlayBlackHoleStrike(enemies.Select(enemy => enemy.VfxSpawnPosition).ToList(),
            enemies.Select(VictimBody).ToList(), room.CombatVfxContainer);
        await WaitMove(moves, View.BlackHoleLook.StrikeHoleTime, allowSkipStop: false);
    }

    /// <summary>
    /// 감마선 대분화 (Gamma-Ray Eruption): the form's hands are brought before the hatch and a black ball with
    /// space in it is gathered between them; it is let go as a black beam through every enemy, the sky showing
    /// through it, smoke driven away along the floor; at the end the beam bursts into pieces and is gone.
    /// Returns when the beam reaches the enemies (<see cref="View.GammaRay.HitTime"/> seconds in), which is
    /// when the damage should land. Fired again while the beam is still out (the card doubled), the beam is
    /// kept out longer and this returns at once. If the form's look is somehow not on, it is put on first,
    /// without the change. Only the enemies' pictures are pushed, not their health bars or their places.
    /// </summary>
    /// <param name="targets">Everyone it goes through. None fires it straight ahead.</param>
    public static async Task GammaRay(Creature owner, IReadOnlyList<Creature> targets)
    {
        NCombatRoom? room = NCombatRoom.Instance;
        if (room?.GetCreatureNode(owner)?.Body is not { } body || AxebotMoves.Of(body) is not { } moves)
        {
            return;
        }

        if (IsInstantMode)
        {
            if (!moves.BlackHoleLook.On)
            {
                moves.BlackHoleLook.Enter(change: false);
            }

            moves.StopAll();
            return;
        }

        if (!moves.BlackHoleLook.On)
        {
            moves.BlackHoleLook.Enter(change: false);
            await WaitMove(moves, View.BlackHoleLook.Length - View.BlackHoleLook.RiseTime - 0.35f, allowSkipStop: false);
        }

        // Asked for after the wait: who stands where may have changed.
        List<NCreature> enemies = targets.Select(room.GetCreatureNode).OfType<NCreature>().ToList();
        if (moves.PlayGammaRay(enemies.Select(enemy => enemy.VfxSpawnPosition).ToList(),
                enemies.Select(VictimBody).ToList(), room.CombatVfxContainer))
        {
            await WaitMove(moves, View.GammaRay.HitTime - Mathf.Max(moves.BlackHoleLook.GammaClock, 0f), allowSkipStop: false);
        }
    }

    /// <summary>
    /// 초신성 수비 (Supernova Defend): a soft light spreads over the Axebot from the middle of its body and it
    /// glows gently for a moment. Starts it and returns at once: the card is not kept waiting. If the form's
    /// look is somehow not on (a fight picked up again half way), it is put on, without the change.
    /// </summary>
    public static void SupernovaDefend(Creature owner)
    {
        if (MovesOf(owner) is not { } moves)
        {
            return;
        }

        if (!moves.BlackHoleLook.On)
        {
            moves.BlackHoleLook.Enter(change: false);
        }

        moves.PlaySupernovaGuard();
    }

    /// <summary>
    /// 초신성 수비's reflection, each time a blocked hit is thrown back: a burst out of the middle of the
    /// Axebot's body, round a black core with a star in it, ribbons wound round it and smoke. Starts it and
    /// returns at once: the damage is not kept waiting. Hit again before it is over, it starts afresh. If
    /// the form's look is somehow not on, it is put on, without the change.
    /// </summary>
    public static void SupernovaReflect(Creature owner)
    {
        if (MovesOf(owner) is not { } moves)
        {
            return;
        }

        if (!moves.BlackHoleLook.On)
        {
            moves.BlackHoleLook.Enter(change: false);
        }

        moves.PlaySupernovaReflect();
    }

    /// <summary>
    /// What most cards with no move of their own get: the rig's own buff motion (the axe and the hammer struck
    /// together twice, the same the game plays for "Cast") and the game's own Axebot buff sound. Nothing waits
    /// for it, and it is not played at all while a real move is running.
    /// </summary>
    public static void Buff(Creature owner)
    {
        if (IsInstantMode || MovesOf(owner) is { Busy: true })
        {
            return;
        }

        SfxCmd.Play(BuildUpSfx);
        _ = CreatureCmd.TriggerAnim(owner, "Cast", 0f);
    }

    /// <summary>
    /// The small thing of 리미터 해제 (steam and red heat) or of 동료 폭파 (the companion goes up): see
    /// <see cref="View.QuickFlourish"/>. Nothing waits for it, and it is not played at all while a real move
    /// is still running.
    /// </summary>
    /// <param name="at">For <see cref="View.QuickFlourish.Kind.Blast"/>: who goes up.</param>
    public static void Flourish(Creature owner, View.QuickFlourish.Kind kind, Creature? at = null)
    {
        if (IsInstantMode)
        {
            return;
        }
        NCombatRoom? room = NCombatRoom.Instance;
        if (room?.GetCreatureNode(owner)?.Body is not { } body || AxebotMoves.Of(body) is not { } moves)
        {
            return;
        }

        moves.SetGlow(PaintJob.Turn(FurnacePalette.FactoryGlow, PaintOf(owner).Inner));
        moves.PlayFlourish(kind, at == null ? null : room.GetCreatureNode(at)?.VfxSpawnPosition, room.CombatVfxContainer);
    }

    private static PaintJob PaintOf(Creature owner) => AppearanceSync.For(owner.Player ?? owner.PetOwner).Paint;

    private static AxebotMoves? MovesOf(Creature owner) =>
        NCombatRoom.Instance?.GetCreatureNode(owner)?.Body is { } body ? AxebotMoves.Of(body) : null;

    /// <summary>
    /// Returns the enemy's Spine sprite (<c>Body</c>) rather than its <c>Visuals</c> container so moving the enemy
    /// during an attack animation never shifts <c>FlyingBounds</c> / <c>GroundedBounds</c> (which would corrupt
    /// <c>NCreature.Hitbox</c> if the enemy triggers <c>UpdateBounds</c> mid-move, e.g. Thieving Hopper).
    /// </summary>
    private static Node2D? VictimBody(NCreature? enemy) => enemy?.Body ?? (Node2D?)enemy?.Visuals;

    private static Vector2? Where(Creature? creature) =>
        creature == null ? null : NCombatRoom.Instance?.GetCreatureNode(creature)?.VfxSpawnPosition;
}
