using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace SuperAxebot.SuperAxebotCode.Cards.Common;

/// <summary>윤활유 보충 (Oil Refill): Draw 2 (3+); if you played a Strike or Defend this turn, gain 1 Energy.</summary>
public sealed class OilRefill() : SuperAxebotCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    protected override bool ShouldGlowGoldInternal => HasPlayedStrikeOrDefendThisTurn;

    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1), new EnergyVar(1)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [EnergyHoverTip];

    private bool HasPlayedStrikeOrDefendThisTurn => CombatState != null
        && CombatManager.Instance.History.CardPlaysFinished.Any(entry =>
            entry.HappenedThisTurn(CombatState)
            && entry.CardPlay.Card.Owner == Owner
            && (entry.CardPlay.Card.Tags.Contains(CardTag.Strike)
                || entry.CardPlay.Card.Tags.Contains(CardTag.Defend)));

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        bool refund = HasPlayedStrikeOrDefendThisTurn;
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        if (refund)
        {
            await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
