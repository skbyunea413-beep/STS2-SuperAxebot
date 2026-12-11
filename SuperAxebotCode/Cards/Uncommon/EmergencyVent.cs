using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using SuperAxebot.SuperAxebotCode.Cards.Basic;
using SuperAxebot.SuperAxebotCode.Cards.Token;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>긴급 개방 (Emergency Vent): 0-cost Exhaust (non-Exhaust+) — Pull Great Eruption into Hand from anywhere.</summary>
public sealed class EmergencyVent() : SuperAxebotCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromCard<GreatEruptionCard>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        List<CardModel> eruptions = (Owner.PlayerCombatState?.AllCards ?? [])
            .Where(c => c is (GreatEruptionCard or GammaRayEruption) && c.Pile is not { Type: PileType.Hand })
            .ToList();
        if (eruptions.Count > 0)
        {
            await CardPileCmd.Add(eruptions, PileType.Hand);
        }
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Exhaust);
    }
}
