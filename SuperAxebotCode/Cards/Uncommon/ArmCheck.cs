using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>무장 점검 (Arm Check): 1 (0+) cost — Put 2 random Strike or Defend cards from your Draw Pile into your Hand.</summary>
public sealed class ArmCheck() : SuperAxebotCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        CardPile drawPile = PileType.Draw.GetPile(Owner);
        List<CardModel> candidates = drawPile.Cards
            .Where(c => c.Tags.Contains(CardTag.Strike) || c.Tags.Contains(CardTag.Defend))
            .ToList();
        int room = CardPile.MaxCardsInHand - PileType.Hand.GetPile(Owner).Cards.Count;
        int count = Math.Min(DynamicVars.Cards.IntValue, Math.Min(candidates.Count, room));
        if (count <= 0)
        {
            return;
        }

        List<CardModel> picked = [];
        for (int i = 0; i < count; i++)
        {
            int idx = Owner.RunState.Rng.CombatCardSelection.NextInt(candidates.Count);
            picked.Add(candidates[idx]);
            candidates.RemoveAt(idx);
        }

        await CardPileCmd.Add(picked, PileType.Hand);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
