using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace SuperAxebot.SuperAxebotCode.Powers;

/// <summary>At the start of your turn, increase Great Eruption's damage by this power's amount.</summary>
public sealed class SuperheatedCorePower : SuperAxebotPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<FurnaceChargePower>(choiceContext, Owner, Amount, Owner, null);
    }
}
