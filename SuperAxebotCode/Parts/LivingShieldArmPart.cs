using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using SuperAxebot.SuperAxebotCode.Commands;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Parts;

/// <summary>Living Shield arm (the Living Shield's shield on the hammer arm): each Defend grants Stock 2.</summary>
public sealed class LivingShieldArmPart : AxebotPart
{
    public const int StockAmount = 2;

    public override PartSlot Slot => PartSlot.Defend;
    public override AxebotRig.Graft Graft => WorkshopGrafts.LivingShield;
    public override PartRarity Rarity => PartRarity.Uncommon;

    public override bool HasExtraCardText => true;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip()];

    public override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay? cardPlay)
    {
        await StockCmd.Stock(choiceContext, Card.Owner, StockAmount, Card);
    }
}
