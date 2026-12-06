using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>무장 점검 (Arm Check): Search your Draw Pile for 1 (2+) Strike or Defend card and put it into your Hand.</summary>
public sealed class ArmCheck() : SuperAxebotCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        CardPile drawPile = PileType.Draw.GetPile(Owner);
        List<CardModel> candidates = drawPile.Cards
            .Where(c => c.Tags.Contains(CardTag.Strike) || c.Tags.Contains(CardTag.Defend))
            .ToList();
        int room = CardPile.MaxCardsInHand - PileType.Hand.GetPile(Owner).Cards.Count;
        int maxCount = Math.Min(DynamicVars.Cards.IntValue, Math.Min(candidates.Count, room));
        if (maxCount <= 0)
        {
            return;
        }

        IEnumerable<CardModel> picked = await CardSelectCmd.FromCombatPile(
            choiceContext, drawPile, Owner,
            new CardSelectorPrefs(CardSelectorPrefs.DiscardSelectionPrompt, 0, maxCount),
            c => c.Tags.Contains(CardTag.Strike) || c.Tags.Contains(CardTag.Defend));
        await CardPileCmd.Add(picked, PileType.Hand);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
