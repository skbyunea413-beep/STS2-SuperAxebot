using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using SuperAxebot.SuperAxebotCode.Extensions;

namespace SuperAxebot.SuperAxebotCode.Powers;

/// <summary>
/// 위상 도약 (Phase Leap): At the start of your next turn, if your Barrier survived, draw 2 cards and gain 1 Energy per stack.
/// </summary>
public sealed class PhaseLeapPower : SuperAxebotPower
{
    private bool _barrierSurvived;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "barrier_power.png".PowerImagePath();
    public override string CustomBigIconPath => "barrier_power.png".BigPowerImagePath();
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<BarrierPower>()];

    internal void MarkBarrierSurvived() => _barrierSurvived = true;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player)
        {
            return;
        }

        int stacks = Amount;
        bool survived = _barrierSurvived || Owner.HasPower<BarrierPower>();
        await PowerCmd.Remove(this);

        if (survived && stacks > 0)
        {
            Flash();
            await CardPileCmd.Draw(choiceContext, 2m * stacks, player);
            await PlayerCmd.GainEnergy(stacks, player);
        }
    }
}
