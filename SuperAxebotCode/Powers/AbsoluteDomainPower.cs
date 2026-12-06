using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Powers;

/// <summary>
/// 절대영역 (Absolute Domain): At the start of each turn, drops by 5 and deploys Barrier equal to its remaining amount.
/// Expires once it reaches 0.
/// </summary>
public sealed class AbsoluteDomainPower : SuperAxebotPower
{
    public const int DecayPerTurn = 5;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<BarrierPower>()];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player)
        {
            return;
        }

        int next = Amount - DecayPerTurn;
        if (next <= 0)
        {
            await PowerCmd.Remove(this);
            return;
        }

        Flash();
        await PowerCmd.ModifyAmount(choiceContext, this, -DecayPerTurn, Owner, null);
        await BarrierCmd.Apply(choiceContext, Owner, next, Owner, null);
    }
}
