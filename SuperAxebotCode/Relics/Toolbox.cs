using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Parts;

namespace SuperAxebot.SuperAxebotCode.Relics;

/// <summary>
/// 공구함 (Toolbox): Uncommon relic (240G, reuses toolbox.png).
/// On pickup, grants 1 random unowned arm part. All Strike cards deal +2 damage and all Defend cards gain +2 Block.
/// </summary>
public sealed class Toolbox : SuperAxebotRelic
{
    public const int StatBonus = 2;

    public override RelicRarity Rarity => RelicRarity.Uncommon;
    public override int MerchantCost => 240;

    public override Task AfterObtained()
    {
        if (Owner.Relics.OfType<SuperheatedFurnace>().FirstOrDefault() is { } furnace
            && SalvagedArm.GrantRandomPart(Owner, furnace) != null)
        {
            Flash();
        }

        return Task.CompletedTask;
    }

    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer,
        CardModel? cardSource, CardPlay? cardPlay)
    {
        if (dealer == Owner.Creature && cardSource != null && cardSource.Tags.Contains(CardTag.Strike)
            && props.IsPoweredAttack())
        {
            return StatBonus;
        }

        return 0m;
    }

    public override decimal ModifyBlockAdditive(Creature target, decimal block, ValueProp props, CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (target == Owner.Creature && cardSource != null && cardSource.Tags.Contains(CardTag.Defend)
            && props.IsPoweredCardOrMonsterMoveBlock())
        {
            return StatBonus;
        }

        return 0m;
    }
}
