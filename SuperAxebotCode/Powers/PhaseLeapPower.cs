using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using SuperAxebot.SuperAxebotCode.Extensions;

namespace SuperAxebot.SuperAxebotCode.Powers;

/// <summary>
/// 위상 도약 (Phase Leap): At the start of your next turn, draw 2 cards and gain 1 Energy per stack.
/// </summary>
public sealed class PhaseLeapPower : SuperAxebotPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "barrier_power.png".PowerImagePath();
    public override string CustomBigIconPath => "barrier_power.png".BigPowerImagePath();

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player)
        {
            return;
        }

        int stacks = Amount;
        await PowerCmd.Remove(this);

        if (stacks > 0)
        {
            Flash();
            await CardPileCmd.Draw(choiceContext, 2m * stacks, player);
            await PlayerCmd.GainEnergy(stacks, player);
        }
    }
}
