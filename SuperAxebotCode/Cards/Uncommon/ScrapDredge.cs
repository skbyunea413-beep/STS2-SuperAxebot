using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Cards.Token;
using SuperAxebot.SuperAxebotCode.Moves;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>
/// 고철 주머니 (Scrap Pocket; 부품 인양 / Scrap Dredge until 2026-12-08, and still so named in code and in its id,
/// which saves keep): 1-cost Uncommon Attack — Move all Scrap from your Exhaust Pile to your Discard Pile,
/// then deal 8 damage to a single enemy for each Scrap moved (multi-hit). Upgrade adds Retain. The show is
/// <see cref="AxebotMoveCmd.ScrapPouch"/>: the scrap is dug out of the furnace and thrown, a piece for each hit.
/// </summary>
public sealed class ScrapDredge() : SuperAxebotCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    private const string CalculatedHitsKey = "CalculatedHits";

    // The game's hook before each hit of an attack; one game version or another may not have it.
    private static readonly bool HitsCanBePaced = AccessTools.Method(typeof(AttackCommand), "BeforeDamage") != null;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move),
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

        // One attack of that many hits, as before; the move throws a piece for each, and each hit's damage
        // waits for its piece. Without the game's hook for that the hits come at the game's own pace.
        await AxebotMoveCmd.ScrapPouch(Owner.Creature, cardPlay.Target, scraps.Count);
        AttackCommand attack = DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(scraps.Count)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithNoAttackerAnim()
            .WithHitFx("vfx/vfx_attack_blunt");
        if (HitsCanBePaced)
        {
            PaceByThePieces(attack);
        }

        await attack.Execute(choiceContext);
        AxebotMoveCmd.ScrapPouchEnough(Owner.Creature);
    }

    // In a method of its own, so that a game without the hook never has to make sense of the call.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void PaceByThePieces(AttackCommand attack)
    {
        int blow = 0;
        attack.BeforeDamage(() => AxebotMoveCmd.ScrapPouchHit(Owner.Creature, blow++));
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}
