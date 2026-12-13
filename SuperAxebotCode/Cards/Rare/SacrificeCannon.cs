using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Cards.Rare;

/// <summary>동료 희생포 (Sacrifice Cannon): 1-cost — If companion is alive, destroy it and deal 2x (3x+) its current HP to ALL enemies.</summary>
public sealed class SacrificeCannon() : SuperAxebotCard(1, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
{
    private const string MultKey = "Mult";

    protected override bool ShouldGlowRedInternal => IsMutable && Owner != null && !StockCmd.IsBuddyAlive(Owner);
    protected override bool ShouldGlowGoldInternal => IsMutable && Owner != null && StockCmd.IsBuddyAlive(Owner);

    protected override IEnumerable<DynamicVar> CanonicalVars => [new IntVar(MultKey, 2m)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState == null || StockCmd.GetAliveBuddy(Owner) is not { } buddy)
        {
            return;
        }

        decimal damage = buddy.CurrentHp * DynamicVars[MultKey].BaseValue;
        await CompatCmd.Kill(buddy, this);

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
        DynamicVars[MultKey].UpgradeValueBy(1m);
    }
}
