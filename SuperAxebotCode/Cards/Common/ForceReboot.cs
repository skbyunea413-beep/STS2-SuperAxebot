using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Cards.Common;

/// <summary>강제 재부팅 (Force Reboot): Discard 1 card, draw 2 (3+) cards, and Stock 3 (5+).</summary>
public sealed class ForceReboot() : SuperAxebotCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    private const string StockKey = "Stock";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new CardsVar(2), new IntVar(StockKey, 3m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip(DynamicVars[StockKey])];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        CardModel? discarded = (await CardSelectCmd.FromHandForDiscard(
            choiceContext,
            Owner,
            new CardSelectorPrefs(SelectionScreenPrompt, 1),
            null,
            this)).FirstOrDefault();
        if (discarded != null)
        {
            await CardCmd.Discard(choiceContext, discarded);
        }

        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        await StockCmd.Stock(choiceContext, Owner, DynamicVars[StockKey].IntValue, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
        DynamicVars[StockKey].UpgradeValueBy(2m);
    }
}
