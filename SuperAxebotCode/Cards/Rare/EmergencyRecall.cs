using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using SuperAxebot.SuperAxebotCode.Cards.Token;

namespace SuperAxebot.SuperAxebotCode.Cards.Rare;

/// <summary>긴급 회수 (Emergency Recall): Shuffle all Scrap from your Exhaust Pile into your Draw Pile. Exhaust. (0+ cost)</summary>
public sealed class EmergencyRecall() : SuperAxebotCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromCard<Scrap>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        List<CardModel> scraps = PileType.Exhaust.GetPile(Owner).Cards
            .Where(c => c is Scrap)
            .ToList();
        if (scraps.Count == 0)
        {
            return;
        }

        await CardPileCmd.Add(scraps, PileType.Draw, CardPilePosition.Random);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
