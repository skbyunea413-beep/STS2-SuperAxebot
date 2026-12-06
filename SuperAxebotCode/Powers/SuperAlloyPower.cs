using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace SuperAxebot.SuperAxebotCode.Powers;

/// <summary>All Strike cards deal extra damage and all Defend cards gain extra Block.</summary>
public sealed class SuperAlloyPower : SuperAxebotPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer,
        CardModel? cardSource, CardPlay? cardPlay)
    {
        if (dealer == Owner && cardSource != null && cardSource.Tags.Contains(CardTag.Strike) && props.IsPoweredAttack())
        {
            return Amount;
        }

        return 0m;
    }

    public override decimal ModifyBlockAdditive(Creature target, decimal block, ValueProp props, CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (target == Owner && cardSource != null && cardSource.Tags.Contains(CardTag.Defend) && props.IsPoweredCardOrMonsterMoveBlock())
        {
            return Amount;
        }

        return 0m;
    }
}
