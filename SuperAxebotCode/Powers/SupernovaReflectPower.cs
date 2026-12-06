using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace SuperAxebot.SuperAxebotCode.Powers;

/// <summary>초신성 반사 (Supernova Reflect): This turn, whenever you block attack damage, reflect that blocked damage back to the attacker.</summary>
public sealed class SupernovaReflectPower : SuperAxebotPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target,
        DamageResult result, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target != Owner || !props.IsPoweredAttack() || result.BlockedDamage <= 0)
        {
            return;
        }

        if (dealer is { IsAlive: true } && dealer != Owner)
        {
            Flash();
            await CreatureCmd.Damage(choiceContext, dealer, result.BlockedDamage * Amount, ValueProp.Unpowered, Owner);
        }
    }

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Side)
        {
            await PowerCmd.Remove(this);
        }
    }
}
