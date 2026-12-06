using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Cards.Common;

/// <summary>긴급 발주 (Rush Order): 1-cost Stock 6 (9+) and Draw 1.</summary>
public sealed class RushOrder() : SuperAxebotCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    private const string StockKey = "Stock";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar(StockKey, 4m), new CardsVar(1)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip(DynamicVars[StockKey])];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await StockCmd.Stock(choiceContext, Owner, DynamicVars[StockKey].IntValue, this);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[StockKey].UpgradeValueBy(2m);
    }
}
