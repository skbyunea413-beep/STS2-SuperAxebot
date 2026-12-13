using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using SuperAxebot.SuperAxebotCode.Cards.Ancient;
using SuperAxebot.SuperAxebotCode.Cards.Basic;
using SuperAxebot.SuperAxebotCode.Cards.Token;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Cards.Rare;

/// <summary>
/// 용광로 폭주 (Meltdown): 0-cost Exhaust — Great Eruption costs 0 this turn and gains +5 (+9) damage this combat.
/// Add 1 Burn into your Discard Pile.
/// </summary>
public sealed class Meltdown() : SuperAxebotCard(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<FurnaceChargePower>(5m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromCard<GreatEruptionCard>(), HoverTipFactory.FromCard<Burn>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<FurnaceChargePower>(choiceContext, Owner.Creature,
            DynamicVars["FurnaceChargePower"].BaseValue, Owner.Creature, this);

        if (Owner.PlayerCombatState != null)
        {
            foreach (CardModel card in Owner.PlayerCombatState.AllCards)
            {
                if (card is GreatEruptionCard or GrandEruptionCard or GammaRayEruption)
                {
                    card.SetToFreeThisTurn();
                }
            }
        }

        if (CombatState != null)
        {
            CardModel burn = CombatState.CreateCard<Burn>(Owner);
            CardPileAddResult result = await CardPileCmd.AddGeneratedCardToCombat(burn, PileType.Discard, Owner);
            CardCmd.PreviewCardPileAdd(result);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["FurnaceChargePower"].UpgradeValueBy(4m);
    }
}
