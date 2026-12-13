using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Hooks;
using SuperAxebot.SuperAxebotCode.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Moves;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>
/// 로켓 타격 (Rocket Strike): 2-cost Strike using the Rocket Punch animation.
/// Hammer arm launches for the first hit, reels the enemy in, and the axe arm smashes for double that damage.
/// </summary>
public sealed class RocketStrike() : SuperAxebotCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(5m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));

        var owner = Owner.Creature;
        var target = cardPlay.Target;
        await AxebotMoveCmd.RocketPunch(owner, target);

        bool EndsFight(decimal damage, ValueProp props)
        {
            if (CombatState is not { } fight || !target.IsAlive || !target.IsPrimaryEnemy ||
                fight.Enemies.Any(e => e.IsAlive && e != target && e.IsPrimaryEnemy)) return false;
            try
            {
                decimal amount = Hook.ModifyDamage(Owner.RunState, fight, target, owner, damage, props, this,
                    cardPlay, ModifyDamageHookType.All, CardPreviewMode.None, out _);
                return CompatCmd.WouldKill(Owner.RunState, fight, target, amount, props, owner, this)
                    && Hook.ShouldDie(Owner.RunState, fight, target, out _) && !Hook.ShouldStopCombatFromEnding(fight);
            }
            catch (Exception error)
            {
                MainFile.Logger.Warn($"Rocket Strike preview unavailable: {error.Message}");
                return false;
            }
        }

        // Hold only the predicted lethal command until the victim clears the screen.
        // A lethal first hit still gets the reel and uppercut, without adding a second hit.
        async Task<AttackCommand> Launch(AttackCommand attack)
        {
            bool won = false;
            try
            {
                await AxebotMoveCmd.RocketExit(owner);
                var result = await attack.WithNoAttackerAnim().Execute(choiceContext);
                won = !target.IsAlive && owner.IsAlive && CombatManager.Instance.IsOverOrEnding;
                return result;
            }
            finally
            {
                await AxebotMoveCmd.RocketHome(owner, won);
            }
        }

        decimal damage = DynamicVars.Damage.BaseValue;
        var punch = DamageCmd.Attack(damage).FromCard(this, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_blunt");
        bool launched = EndsFight(damage, ValueProp.Move) && AxebotMoveCmd.ArmRocketFinish(owner);
        AttackCommand first = launched ? await Launch(punch) : await punch.Execute(choiceContext);
        if (launched && !target.IsAlive) return;

        int firstHitDamage = first.Results.SelectMany(list => list).FirstOrDefault()?.TotalDamage
            ?? DynamicVars.Damage.IntValue;
        decimal second = firstHitDamage * 2m;
        if (!launched && firstHitDamage > 0 && EndsFight(second, ValueProp.Move | ValueProp.Unpowered)
            && AxebotMoveCmd.ArmRocketFinish(owner))
        {
            await Launch(DamageCmd.Attack(second).Unpowered().FromCard(this, cardPlay)
                .Targeting(target).WithHitFx("vfx/vfx_attack_slash"));
            return;
        }

        if (!launched) await AxebotMoveCmd.RocketPunchSmash();
        if (target.IsAlive && firstHitDamage > 0)
        {
            await DamageCmd.Attack(second).Unpowered().FromCard(this, cardPlay)
                .Targeting(target).WithHitFx("vfx/vfx_attack_slash").Execute(choiceContext);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}
