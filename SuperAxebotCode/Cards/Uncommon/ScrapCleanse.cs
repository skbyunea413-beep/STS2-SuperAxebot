using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>고철 정화 (Scrap Cleanse): Stock 4 (6+) and Exhaust 1 chosen card from your Draw Pile.</summary>
public sealed class ScrapCleanse() : SuperAxebotCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    private const string StockKey = "Stock";

    protected override IEnumerable<DynamicVar> CanonicalVars => [new IntVar(StockKey, 4m)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip(DynamicVars[StockKey])];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await StockCmd.Stock(choiceContext, Owner, DynamicVars[StockKey].IntValue, this);

        CardPile drawPile = PileType.Draw.GetPile(Owner);
        if (drawPile.Cards.Count == 0)
        {
            return;
        }

        IEnumerable<CardModel> picked = await CardSelectCmd.FromCombatPile(
            choiceContext, drawPile, Owner,
            new CardSelectorPrefs(CardSelectorPrefs.ExhaustSelectionPrompt, 1));
        foreach (CardModel card in picked)
        {
            await CardCmd.Exhaust(choiceContext, card);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars[StockKey].UpgradeValueBy(2m);
    }
}
