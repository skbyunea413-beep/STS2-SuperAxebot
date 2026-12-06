using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Moves;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Cards.Rare;

/// <summary>
/// 드릴 돌파 (Drill Break): 3-cost super-robot finisher using the Drill Break animation.
/// Ignores Block and deals 28 (36+) damage plus this combat's Furnace Charge bonus.
/// </summary>
public sealed class DrillBreakCard() : SuperAxebotCard(3, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(28m, ValueProp.Move | ValueProp.Unblockable)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));

        await AxebotMoveCmd.DrillBreak(Owner.Creature, cardPlay.Target);
        await AxebotMoveCmd.DrillBreakBlast();

        if (cardPlay.Target.IsAlive)
        {
            // FurnaceChargePower boosts DrillBreakCard via ModifyDamageAdditive so preview matches execution.
            await CreatureCmd.Damage(choiceContext, cardPlay.Target, DynamicVars.Damage.BaseValue,
                ValueProp.Move | ValueProp.Unblockable, Owner.Creature, this, cardPlay);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(8m);
    }
}
