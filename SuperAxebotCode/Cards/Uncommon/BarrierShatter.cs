using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>역장 붕괴 (Barrier Shatter): Remove your Barrier and deal 150% (200%+) of its value as damage to ALL enemies.</summary>
public sealed class BarrierShatter() : SuperAxebotCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
{
    private const string PercentKey = "Percent";

    protected override bool ShouldGlowGoldInternal => IsMutable && Owner?.Creature.HasPower<BarrierPower>() == true;
    protected override bool ShouldGlowRedInternal => IsMutable && Owner?.Creature.HasPower<BarrierPower>() != true;

    protected override IEnumerable<DynamicVar> CanonicalVars => [new IntVar(PercentKey, 150m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<BarrierPower>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState == null || Owner.Creature.GetPower<BarrierPower>() is not { Amount: > 0 } barrier)
        {
            return;
        }

        int value = barrier.Amount;
        await PowerCmd.Remove(barrier);

        decimal damage = Math.Floor(value * DynamicVars[PercentKey].BaseValue / 100m);
        if (damage > 0m && CombatState.HittableEnemies.Count > 0)
        {
            await DamageCmd.Attack(damage)
                .FromCard(this, cardPlay)
                .TargetingAllOpponents(CombatState)
                .WithHitFx("vfx/vfx_attack_blunt")
                .Execute(choiceContext);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars[PercentKey].UpgradeValueBy(50m);
    }
}
