using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Cards.Token;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>
/// 부품 인양 (Scrap Dredge): 1-cost Uncommon Attack — Move all Scrap from your Exhaust Pile to your Discard Pile,
/// then deal 2 (3+) damage to a single enemy for each Scrap moved (multi-hit).
/// </summary>
public sealed class ScrapDredge() : SuperAxebotCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    private const string CalculatedHitsKey = "CalculatedHits";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(2m, ValueProp.Move),
        new CalculationBaseVar(0m),
        new CalculationExtraVar(1m),
        new CalculatedVar(CalculatedHitsKey).WithMultiplier((CardModel card, Creature? _) =>
            card.CombatState != null && card.Owner != null
                ? PileType.Exhaust.GetPile(card.Owner).Cards.Count(c => c is Scrap)
                : 0)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromCard<Scrap>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));

        List<CardModel> scraps = PileType.Exhaust.GetPile(Owner).Cards
            .Where(c => c is Scrap)
            .ToList();
        if (scraps.Count == 0)
        {
            return;
        }

        await CardPileCmd.Add(scraps, PileType.Discard);

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(scraps.Count)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
    }
}
