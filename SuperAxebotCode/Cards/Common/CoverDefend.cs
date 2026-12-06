using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Cards.Common;

/// <summary>엄호 수비 (Cover Defend): 1-cost Defend + Stock 4 (6+).</summary>
public sealed class CoverDefend() : SuperAxebotCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    private const string StockKey = "Stock";

    public override bool GainsBlock => true;
    protected override HashSet<CardTag> CanonicalTags => [CardTag.Defend];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(5m, ValueProp.Move), new IntVar(StockKey, 3m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip(DynamicVars[StockKey])];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await StockCmd.Stock(choiceContext, Owner, DynamicVars[StockKey].IntValue, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars[StockKey].UpgradeValueBy(1m);
    }
}
