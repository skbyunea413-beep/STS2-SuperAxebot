using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using SuperAxebot.SuperAxebotCode.Commands;
using SuperAxebot.SuperAxebotCode.Extensions;

namespace SuperAxebot.SuperAxebotCode.Powers;

/// <summary>
/// 예비기 교체 (Hot Swap): At the start of your next turn, Stock equal to this power's amount (the HP of the
/// evacuated companion), then expire.
/// </summary>
public sealed class HotSwapPower : SuperAxebotPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "shadow_protocol_power.png".PowerImagePath();
    public override string CustomBigIconPath => "shadow_protocol_power.png".BigPowerImagePath();
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip()];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player)
        {
            return;
        }

        int savedHp = Amount;
        Flash();
        await PowerCmd.Remove(this);
        if (savedHp > 0)
        {
            await StockCmd.Stock(choiceContext, player, savedHp, this);
        }
    }
}
