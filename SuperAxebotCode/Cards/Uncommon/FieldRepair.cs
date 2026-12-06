using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>긴급 수리 (Field Repair): Stock 5 (7+) and heal your companion for 8 (12+) HP.</summary>
public sealed class FieldRepair() : SuperAxebotCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    private const string StockKey = "Stock";
    private const string HealKey = "Heal";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar(StockKey, 5m), new IntVar(HealKey, 8m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip(DynamicVars[StockKey])];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await StockCmd.Stock(choiceContext, Owner, DynamicVars[StockKey].IntValue, this);
        if (StockCmd.GetAliveBuddy(Owner) is { } buddy)
        {
            await CreatureCmd.Heal(buddy, DynamicVars[HealKey].BaseValue);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars[StockKey].UpgradeValueBy(2m);
        DynamicVars[HealKey].UpgradeValueBy(4m);
    }
}
