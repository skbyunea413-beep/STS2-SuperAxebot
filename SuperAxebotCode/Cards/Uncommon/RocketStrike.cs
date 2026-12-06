using MegaCrit.Sts2.Core.Commands;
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

        await AxebotMoveCmd.RocketPunch(Owner.Creature, cardPlay.Target);
        AttackCommand first = await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        int firstHitDamage = first.Results.SelectMany(list => list).FirstOrDefault()?.TotalDamage
            ?? DynamicVars.Damage.IntValue;
        await AxebotMoveCmd.RocketPunchSmash();

        if (cardPlay.Target.IsAlive && firstHitDamage > 0)
        {
            await DamageCmd.Attack(firstHitDamage * 2m)
                .Unpowered()
                .FromCard(this, cardPlay)
                .Targeting(cardPlay.Target)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}
