using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using SuperAxebot.SuperAxebotCode.Cards.Basic;
using SuperAxebot.SuperAxebotCode.Cards.Token;
using SuperAxebot.SuperAxebotCode.Extensions;

namespace SuperAxebot.SuperAxebotCode.Powers;

/// <summary>연쇄 점화 (Chain Ignition): Whenever you play a Scrap, increase Great Eruption's damage this combat.</summary>
public sealed class ChainIgnitionPower : SuperAxebotPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "furnace_charge_power.png".PowerImagePath();
    public override string CustomBigIconPath => "furnace_charge_power.png".BigPowerImagePath();

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromCard<Scrap>(), HoverTipFactory.FromCard<GreatEruptionCard>()];

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner.Player || cardPlay.Card is not Scrap)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<FurnaceChargePower>(choiceContext, Owner, Amount, Owner, null);
    }
}
