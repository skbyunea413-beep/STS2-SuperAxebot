using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>부품 인양 (Scrap Dredge): Put up to 2 (3+) cards from your Discard Pile into your Hand. Exhaust.</summary>
public sealed class ScrapDredge() : SuperAxebotCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        CardPile discard = PileType.Discard.GetPile(Owner);
        int room = CardPile.MaxCardsInHand - PileType.Hand.GetPile(Owner).Cards.Count;
        int maxCount = Math.Min(DynamicVars.Cards.IntValue, Math.Min(discard.Cards.Count, room));
        if (maxCount <= 0)
        {
            return;
        }

        IEnumerable<CardModel> picked = await CardSelectCmd.FromCombatPile(
            choiceContext, discard, Owner,
            new CardSelectorPrefs(CardSelectorPrefs.DiscardSelectionPrompt, 0, maxCount));
        await CardPileCmd.Add(picked, PileType.Hand);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
