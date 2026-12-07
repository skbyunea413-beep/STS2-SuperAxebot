using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using SuperAxebot.SuperAxebotCode.Cards.Token;

namespace SuperAxebot.SuperAxebotCode.Cards.Basic;

/// <summary>시동 (Boot Up): 1-cost Uncommon Skill — Shuffle 3 (5+) Scrap into your Draw Pile.</summary>
public sealed class BootUp() : SuperAxebotCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(3)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromCard<Scrap>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState == null)
        {
            return;
        }

        int count = DynamicVars.Cards.IntValue;
        List<CardPileAddResult> preview = [];
        for (int i = 0; i < count; i++)
        {
            CardModel scrap = CombatState.CreateCard<Scrap>(Owner);
            preview.Add(await CardPileCmd.AddGeneratedCardToCombat(
                scrap, PileType.Draw, Owner, CardPilePosition.Random));
        }

        CardCmd.PreviewCardPileAdd(preview);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(2m);
    }
}
