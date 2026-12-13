using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>현장 증원 (Field Reinforce): 2-cost — Stock 9 (11+).</summary>
public sealed class FieldReinforce() : SuperAxebotCard(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    private const string StockKey = "Stock";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar(StockKey, 9m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [StockCmd.HoverTip(DynamicVars[StockKey])];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await StockCmd.Stock(choiceContext, Owner, DynamicVars[StockKey].IntValue, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[StockKey].UpgradeValueBy(2m);
    }
}
