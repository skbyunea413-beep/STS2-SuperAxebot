using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Commands;
using SuperAxebot.SuperAxebotCode.Moves;
using SuperAxebot.SuperAxebotCode.Moves.View;

namespace SuperAxebot.SuperAxebotCode.Cards.Rare;

/// <summary>
/// 동료 난타 (Buddy Barrage): Dismantles your live companion into 10 flying scrap pieces and punches them
/// into random enemies, destroying the companion.
/// </summary>
public sealed class BuddyBarrageCard() : SuperAxebotCard(2, CardType.Attack, CardRarity.Rare, TargetType.RandomEnemy)
{
    private const int Blows = BuddyBarrage.DefaultBlows;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(3m, ValueProp.Move), new IntVar("HitCount", Blows)];

    protected override bool ShouldGlowRedInternal => IsMutable && Owner != null && !StockCmd.IsBuddyAlive(Owner);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState == null || StockCmd.GetAliveBuddy(Owner) is not { } buddy)
        {
            return;
        }

        List<Creature> enemies = CombatState.HittableEnemies.ToList();
        if (enemies.Count == 0)
        {
            return;
        }

        int blows = DynamicVars["HitCount"].IntValue;
        int[] plan = new int[blows];
        for (int i = 0; i < blows; i++)
        {
            plan[i] = Owner.RunState.Rng.CombatTargets.NextInt(enemies.Count);
        }

        await AxebotMoveCmd.BuddyBarrage(Owner.Creature, buddy, enemies, plan);
        await CompatCmd.Kill(buddy, this);

        for (int i = 0; i < blows; i++)
        {
            // Each blow's damage as its piece reaches the enemy: the move sets the pace, and the Axebot is not
            // made to swing its ordinary attack for every one of them on top of it.
            await AxebotMoveCmd.BuddyBarrageHit(Owner.Creature, i, blows);

            Creature? target = enemies[plan[i]];
            if (!target.IsAlive)
            {
                IReadOnlyList<Creature> alive = CombatState.HittableEnemies;
                if (alive.Count == 0)
                {
                    break;
                }

                target = alive[Owner.RunState.Rng.CombatTargets.NextInt(alive.Count)];
            }

            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .FromCard(this, cardPlay)
                .Targeting(target)
                .WithNoAttackerAnim()
                .WithHitFx("vfx/vfx_attack_blunt")
                .Execute(choiceContext);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
    }
}
