using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Cards.Rare;

/// <summary>예비기 총출동 (Full Deployment): 3-cost Exhaust — Stock 18 (24+).</summary>
public sealed class FullDeployment() : SuperAxebotCard(3, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    private const string StockKey = "Stock";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars => [new IntVar(StockKey, 18m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip(DynamicVars[StockKey])];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await StockCmd.Stock(choiceContext, Owner, DynamicVars[StockKey].IntValue, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[StockKey].UpgradeValueBy(6m);
    }
}
