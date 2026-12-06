using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Powers;

/// <summary>합체 프로토콜 (Combine Protocol): At the end of your turn, gain Block equal to your companion's current HP (times Amount).</summary>
public sealed class CombineProtocolPower : SuperAxebotPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip()];

    public override async Task BeforeSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != Owner.Side || Owner.Player == null)
        {
            return;
        }

        if (StockCmd.GetAliveBuddy(Owner.Player) is { CurrentHp: > 0 } buddy)
        {
            Flash();
            await CreatureCmd.GainBlock(Owner, buddy.CurrentHp * Amount, ValueProp.Unpowered, null);
        }
    }
}
