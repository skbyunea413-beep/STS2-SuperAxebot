using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using SuperAxebot.SuperAxebotCode.Cards.Basic;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Cards.Rare;

/// <summary>연쇄 점화 (Chain Ignition): Exhaust 1 card in Hand; empower Great Eruption by 10 (15+) times its cost. Exhaust.</summary>
public sealed class ChainIgnition() : SuperAxebotCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    private const string MultKey = "Mult";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars => [new IntVar(MultKey, 10m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromCard<GreatEruptionCard>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        IEnumerable<CardModel> picked = await CardSelectCmd.FromHand(
            choiceContext, Owner,
            new CardSelectorPrefs(CardSelectorPrefs.ExhaustSelectionPrompt, 1),
            null, this);

        foreach (CardModel card in picked)
        {
            int cost = Math.Max(0, card.EnergyCost.Canonical);
            await CardCmd.Exhaust(choiceContext, card);
            if (cost > 0)
            {
                await PowerCmd.Apply<FurnaceChargePower>(choiceContext, Owner.Creature,
                    cost * DynamicVars[MultKey].BaseValue, Owner.Creature, this);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars[MultKey].UpgradeValueBy(5m);
    }
}
