using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;

namespace SuperAxebot.SuperAxebotCode.Powers;

/// <summary>Playing a Strike gains Block; playing a Defend increases Great Eruption's damage.</summary>
public sealed class GearSyncPower : SuperAxebotPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner?.Creature != Owner)
        {
            return;
        }

        if (cardPlay.Card.Tags.Contains(CardTag.Strike))
        {
            Flash();
            await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
        }

        if (cardPlay.Card.Tags.Contains(CardTag.Defend))
        {
            Flash();
            await PowerCmd.Apply<FurnaceChargePower>(choiceContext, Owner, Amount, Owner, null);
        }
    }
}
