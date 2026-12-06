using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace SuperAxebot.SuperAxebotCode.Cards.Rare;

/// <summary>긴급 회수 (Emergency Recall): Choose 1 (2+) card(s) from your Exhaust Pile, return to Hand, and set cost to 0 this turn. Exhaust.</summary>
public sealed class EmergencyRecall() : SuperAxebotCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        CardPile exhaust = PileType.Exhaust.GetPile(Owner);
        int room = CardPile.MaxCardsInHand - PileType.Hand.GetPile(Owner).Cards.Count;
        int maxCount = Math.Min(DynamicVars.Cards.IntValue, Math.Min(exhaust.Cards.Count, room));
        if (maxCount <= 0)
        {
            return;
        }

        IEnumerable<CardModel> picked = await CardSelectCmd.FromCombatPile(
            choiceContext, exhaust, Owner,
            new CardSelectorPrefs(CardSelectorPrefs.DiscardSelectionPrompt, 0, maxCount));
        foreach (CardModel card in picked)
        {
            card.SetToFreeThisTurn();
            await CardPileCmd.Add(card, PileType.Hand);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
