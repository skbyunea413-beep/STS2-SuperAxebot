using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using SuperAxebot.SuperAxebotCode.Cards.Token;

namespace SuperAxebot.SuperAxebotCode.Cards.Rare;

/// <summary>긴급 회수 (Emergency Recall): 0-cost Exhaust (removes Exhaust on upgrade) — Move all Scrap from your Exhaust Pile into your Hand.</summary>
public sealed class EmergencyRecall() : SuperAxebotCard(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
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

        await CardPileCmd.Add(scraps, PileType.Hand);
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Exhaust);
    }
}
