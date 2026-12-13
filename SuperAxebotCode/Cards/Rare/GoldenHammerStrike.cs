using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Commands;
using SuperAxebot.SuperAxebotCode.Moves;

namespace SuperAxebot.SuperAxebotCode.Cards.Rare;

/// <summary>
/// 황금 망치 타격 (Golden Hammer Strike): 30-cost Strike dealing 30 (40+) damage to ALL enemies.
/// Costs 1 less Energy for each point of Stock gained this combat.
/// </summary>
public sealed class GoldenHammerStrike() : SuperAxebotCard(30, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
{
    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(30m, ValueProp.Move)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip()];

    public override Task AfterCardEnteredCombat(CardModel card)
    {
        if (card != this || IsClone)
        {
            return Task.CompletedTask;
        }

        int gained = StockCmd.TotalStockThisCombat(CombatState, Owner);
        if (gained > 0)
        {
            EnergyCost.AddThisCombat(-gained);
        }

        return Task.CompletedTask;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState == null)
        {
            return;
        }

        var owner = Owner.Creature;
        bool roller = await GoldenHammerStrikeLink.BeforeHit(this, cardPlay);
        if (CombatState == null) return;
        var strike = DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_blunt");
        if (roller) strike.WithNoAttackerAnim();
        await strike.Execute(choiceContext);
        if (roller) await AxebotMoveCmd.RollerHome(owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(10m);
    }
}
