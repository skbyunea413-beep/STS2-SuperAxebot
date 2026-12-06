using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;

namespace SuperAxebot.SuperAxebotCode.Powers;

/// <summary>
/// Whenever your Barrier negates an attack, increase Great Eruption's damage by this power's amount.
/// Whenever your Barrier breaks, deal damage equal to its threshold to ALL enemies.
/// </summary>
public sealed class BarrierFeedbackPower : SuperAxebotPower, IBarrierListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public async Task OnBarrierBlocked(PlayerChoiceContext choiceContext, Creature owner, Creature? dealer)
    {
        Flash();
        await PowerCmd.Apply<FurnaceChargePower>(choiceContext, owner, Amount, owner, null);
    }

    public async Task OnBarrierBroken(PlayerChoiceContext choiceContext, Creature owner, Creature? dealer,
        int brokenThreshold)
    {
        if (brokenThreshold <= 0 || owner.CombatState == null)
        {
            return;
        }

        Flash();
        await CreatureCmd.Damage(choiceContext, owner.CombatState.HittableEnemies, brokenThreshold, ValueProp.Unpowered,
            owner);
    }
}
