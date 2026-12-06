using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using SuperAxebot.SuperAxebotCode.Cards.Token;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>부품 인양 (Scrap Dredge): Return up to 2 (3+) Scrap from your Exhaust Pile to your Hand. Exhaust.</summary>
public sealed class ScrapDredge() : SuperAxebotCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromCard<Scrap>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        List<CardModel> scraps = PileType.Exhaust.GetPile(Owner).Cards
            .Where(c => c is Scrap)
            .ToList();
        int room = CardPile.MaxCardsInHand - PileType.Hand.GetPile(Owner).Cards.Count;
        int maxCount = Math.Min(DynamicVars.Cards.IntValue, Math.Min(scraps.Count, room));
        if (maxCount <= 0)
        {
            return;
        }

        IEnumerable<CardModel> picked = scraps.Count <= maxCount
            ? scraps
            : await CardSelectCmd.FromSimpleGrid(
                choiceContext, scraps, Owner,
                new CardSelectorPrefs(CardSelectorPrefs.DiscardSelectionPrompt, 0, maxCount));
        await CardPileCmd.Add(picked, PileType.Hand);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
