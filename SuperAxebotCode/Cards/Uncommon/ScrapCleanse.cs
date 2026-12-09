using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using SuperAxebot.SuperAxebotCode.Cards.Token;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>고철 정화 (Scrap Cleanse): Stock 4 (6+) and optionally Transform up to 1 (2+) non-Eternal card(s) in your Draw Pile into Scrap.</summary>
public sealed class ScrapCleanse() : SuperAxebotCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    private const string StockKey = "Stock";

    protected override IEnumerable<DynamicVar> CanonicalVars => [new IntVar(StockKey, 4m), new CardsVar(1)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [StockCmd.HoverTip(DynamicVars[StockKey]), HoverTipFactory.FromCard<Scrap>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await StockCmd.Stock(choiceContext, Owner, DynamicVars[StockKey].IntValue, this);

        List<CardModel> candidates = PileType.Draw.GetPile(Owner).Cards
            .Where(c => !c.Keywords.Contains(CardKeyword.Eternal))
            .ToList();
        if (candidates.Count == 0)
        {
            return;
        }

        int count = Math.Min(DynamicVars.Cards.IntValue, candidates.Count);
        IEnumerable<CardModel> picked = await CardSelectCmd.FromSimpleGrid(
            choiceContext, candidates, Owner,
            new CardSelectorPrefs(CardSelectorPrefs.TransformSelectionPrompt, 0, count));
        foreach (CardModel card in picked)
        {
            await CardCmd.TransformTo<Scrap>(card);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars[StockKey].UpgradeValueBy(2m);
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
