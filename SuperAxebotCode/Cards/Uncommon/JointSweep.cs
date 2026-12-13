using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>합동 일격 (Joint Sweep): Companion deals 10 (14+) damage to ALL enemies and applies 1 (2+) Vulnerable.</summary>
public sealed class JointSweep() : SuperAxebotCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
{
    private const string BuddyDamageKey = "BuddyDamage";

    protected override bool ShouldGlowRedInternal => IsMutable && Owner != null && !StockCmd.IsBuddyAlive(Owner);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar(BuddyDamageKey, 10m), new PowerVar<VulnerablePower>(1m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [StockCmd.HoverTip(), HoverTipFactory.FromPower<VulnerablePower>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState == null || StockCmd.GetAliveBuddy(Owner) is not { } buddy)
        {
            return;
        }

        IReadOnlyList<Creature> enemies = CombatState.HittableEnemies;
        if (enemies.Count == 0)
        {
            return;
        }

        await StockCmd.BuddyAttackAll(choiceContext, buddy, enemies, DynamicVars[BuddyDamageKey].BaseValue);

        List<Creature> alive = CombatState.HittableEnemies.ToList();
        if (alive.Count > 0)
        {
            await PowerCmd.Apply<VulnerablePower>(choiceContext, alive,
                DynamicVars["VulnerablePower"].BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars[BuddyDamageKey].UpgradeValueBy(4m);
        DynamicVars["VulnerablePower"].UpgradeValueBy(1m);
    }
}
