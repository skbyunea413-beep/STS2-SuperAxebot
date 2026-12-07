using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Parts;

namespace SuperAxebot.SuperAxebotCode.Powers;

/// <summary>
/// 양팔 공명 (Dual Resonance): Strikes also trigger your docked Hammer Arm part, and Defends also trigger
/// your docked Axe Arm part (dual-tagged cards already trigger both via SuperheatedFurnace).
/// </summary>
public sealed class DualResonancePower : SuperAxebotPower
{
    private readonly HashSet<(CardModel, ModelId)> _usedOncePerCard = [];

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer,
        CardModel? cardSource, CardPlay? cardPlay)
    {
        if (dealer != Owner || Owner.Player == null || cardSource == null || PartInstaller.IsDualTagged(cardSource))
        {
            return 0m;
        }

        if (cardSource.Tags.Contains(CardTag.Defend))
        {
            AxebotPart? strikeArm = PartInstaller.Docked(Owner.Player, PartSlot.Strike);
            if (strikeArm != null && cardSource.Enchantment?.Id != strikeArm.Id)
            {
                if (strikeArm.OncePerCard && _usedOncePerCard.Contains((cardSource, strikeArm.Id)))
                {
                    return 0m;
                }

                return strikeArm.EnchantDamageAdditive(amount, props);
            }
        }

        return 0m;
    }

    public override decimal ModifyBlockAdditive(Creature target, decimal block, ValueProp props, CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (target != Owner || Owner.Player == null || cardSource == null || PartInstaller.IsDualTagged(cardSource)
            || !props.IsPoweredCardOrMonsterMoveBlock())
        {
            return 0m;
        }

        if (cardSource.Tags.Contains(CardTag.Strike))
        {
            AxebotPart? defendArm = PartInstaller.Docked(Owner.Player, PartSlot.Defend);
            if (defendArm != null && cardSource.Enchantment?.Id != defendArm.Id)
            {
                return defendArm.EnchantBlockAdditive(block);
            }
        }

        return 0m;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Player == null || cardPlay.Card.Owner != Owner.Player || PartInstaller.IsDualTagged(cardPlay.Card))
        {
            return;
        }

        AxebotPart? extraArm = null;
        if (cardPlay.Card.Tags.Contains(CardTag.Strike))
        {
            extraArm = PartInstaller.Docked(Owner.Player, PartSlot.Defend);
        }
        else if (cardPlay.Card.Tags.Contains(CardTag.Defend))
        {
            extraArm = PartInstaller.Docked(Owner.Player, PartSlot.Strike);
        }

        if (extraArm == null || cardPlay.Card.Enchantment?.Id == extraArm.Id)
        {
            return;
        }

        if (extraArm.OncePerCard && !_usedOncePerCard.Add((cardPlay.Card, extraArm.Id)))
        {
            return;
        }

        Flash();
        AxebotPart temp = (AxebotPart)extraArm.ToMutable();
        temp.Card = cardPlay.Card;
        await temp.OnPlay(choiceContext, cardPlay);
    }
}
