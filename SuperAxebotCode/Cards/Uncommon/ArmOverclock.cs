using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>팔 오버클럭 (Arm Overclock): Innate. Reduce the cost of all Strike and Defend cards in Hand by 1 this turn.</summary>
public sealed class ArmOverclock() : SuperAxebotCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Innate];
    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        foreach (CardModel card in Owner.PlayerCombatState?.Hand.Cards ?? [])
        {
            if (card.Tags.Contains(CardTag.Strike) || card.Tags.Contains(CardTag.Defend))
            {
                card.EnergyCost.AddThisTurn(-1, reduceOnly: true);
            }
        }

        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
