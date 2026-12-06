using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Powers;

/// <summary>합체 프로토콜 (Combine Protocol): While your companion is alive, your attacks deal +Amount damage and it heals at end of turn.</summary>
public sealed class CombineProtocolPower : SuperAxebotPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip()];

    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer,
        CardModel? cardSource, CardPlay? cardPlay)
    {
        if (dealer == Owner && Owner.Player != null && props.IsPoweredAttack() && StockCmd.IsBuddyAlive(Owner.Player))
        {
            return Amount;
        }

        return 0m;
    }

    public override async Task BeforeSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != Owner.Side || Owner.Player == null)
        {
            return;
        }

        if (StockCmd.GetAliveBuddy(Owner.Player) is { } buddy)
        {
            Flash();
            await CreatureCmd.Heal(buddy, Amount + 2m);
        }
    }
}
