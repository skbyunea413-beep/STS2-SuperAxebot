using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>소각 수비 (Purge Defend): 1-cost Defend — gain 7 (9+) Block and Exhaust 1 random (chosen+) card in Hand.</summary>
public sealed class PurgeDefend() : SuperAxebotCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool GainsBlock => true;
    protected override HashSet<CardTag> CanonicalTags => [CardTag.Defend];

    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(7m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        IReadOnlyList<CardModel> hand = PileType.Hand.GetPile(Owner).Cards;
        if (hand.Count == 0)
        {
            return;
        }

        if (IsUpgraded)
        {
            IEnumerable<CardModel> picked = await CardSelectCmd.FromHand(
                choiceContext, Owner,
                new CardSelectorPrefs(CardSelectorPrefs.ExhaustSelectionPrompt, 1),
                null, this);
            foreach (CardModel card in picked)
            {
                await CardCmd.Exhaust(choiceContext, card);
            }
        }
        else
        {
            CardModel randomCard = hand[Owner.RunState.Rng.CombatCardSelection.NextInt(hand.Count)];
            await CardCmd.Exhaust(choiceContext, randomCard);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}
