using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Commands;
using SuperAxebot.SuperAxebotCode.Discs;
using SuperAxebot.SuperAxebotCode.Moves;
using SuperAxebot.SuperAxebotCode.Powers;
using SuperAxebot.SuperAxebotCode.Relics;

namespace SuperAxebot.SuperAxebotCode.Cards.Token;

/// <summary>
/// 감마선 대분화 (Gamma-Ray Eruption): Cosmic Form Great Eruption — deals 8 (10+) damage 3 times to ALL enemies
/// and applies 8 (10+) Vulnerable. Inherits Furnace Charge, Boss Discs, Double Eruption, and Furnace Wall synergies.
/// </summary>
public sealed class GammaRayEruption() : SuperAxebotCard(2, CardType.Attack, CardRarity.Token, TargetType.AllEnemies)
{
    public override bool CanBeGeneratedInCombat => false;
    public override bool CanBeGeneratedByModifiers => false;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move),
        new IntVar("HitCount", 3m),
        new PowerVar<VulnerablePower>(8m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<VulnerablePower>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState == null)
        {
            return;
        }

        SuperheatedFurnace? furnace = Owner.Relics.OfType<SuperheatedFurnace>().FirstOrDefault();
        int triggers = 1 + Owner.Creature.GetPowerAmount<DoubleEruptionPower>()
            + (furnace?.HasDisc(BossDiscId.EmperorCrab) == true ? 1 : 0);

        decimal baseDamage = DynamicVars.Damage.BaseValue;
        if (furnace != null)
        {
            if (furnace.HasDisc(BossDiscId.SoulFysh))
            {
                baseDamage += 6m;
            }

            if (furnace.HasDisc(BossDiscId.TheInsatiable))
            {
                baseDamage += 10m;
            }

            if (furnace.HasDisc(BossDiscId.WaterfallGiant))
            {
                baseDamage += Owner.Creature.Block;
            }

            if (furnace.HasDisc(BossDiscId.CeremonialBeast))
            {
                int str = Owner.Creature.GetPowerAmount<StrengthPower>();
                if (str > 0)
                {
                    baseDamage += str;
                }
            }
        }

        int wallBlock = Owner.Creature.GetPowerAmount<FurnaceWallPower>();

        for (int t = 0; t < triggers; t++)
        {
            List<Creature> victims = CombatState.HittableEnemies.ToList();
            if (victims.Count == 0)
            {
                break;
            }

            await AxebotMoveCmd.GreatEruptionAll(Owner.Creature, victims);

            bool unblockable = furnace?.HasDisc(BossDiscId.SoulFysh) == true;
            List<DamageResult> damageResults = [];
            int hits = DynamicVars["HitCount"].IntValue;
            if (unblockable)
            {
                for (int h = 0; h < hits; h++)
                {
                    List<Creature> aliveNow = CombatState.HittableEnemies.ToList();
                    if (aliveNow.Count == 0)
                    {
                        break;
                    }

                    damageResults.AddRange(await CompatCmd.DamageMany(choiceContext, aliveNow, baseDamage,
                        ValueProp.Move | ValueProp.Unblockable, Owner.Creature, this, cardPlay));
                }
            }
            else
            {
                AttackCommand finished = await DamageCmd.Attack(baseDamage)
                    .WithHitCount(hits)
                    .FromCard(this, cardPlay)
                    .TargetingAllOpponents(CombatState)
                    .WithHitFx("vfx/vfx_attack_blunt")
                    .Execute(choiceContext);
                damageResults.AddRange(finished.Results.SelectMany(list => list));
            }

            List<Creature> aliveVictims = victims.Where(v => v.IsAlive).ToList();
            if (aliveVictims.Count > 0)
            {
                await PowerCmd.Apply<VulnerablePower>(choiceContext, aliveVictims,
                    DynamicVars["VulnerablePower"].BaseValue, Owner.Creature, this);
            }

            if (furnace != null)
            {
                if (furnace.HasDisc(BossDiscId.Vantom) && aliveVictims.Count > 0)
                {
                    await PowerCmd.Apply<WeakPower>(choiceContext, aliveVictims, 2m, Owner.Creature, this);
                }

                if (furnace.HasDisc(BossDiscId.LagavulinMatriarch) && aliveVictims.Count > 0)
                {
                    await PowerCmd.Apply<StrengthPower>(choiceContext, aliveVictims, -2m, Owner.Creature, this);
                }

                if (furnace.HasDisc(BossDiscId.TheKin) && StockCmd.GetAliveBuddy(Owner) is { } buddy)
                {
                    foreach (Creature enemy in aliveVictims)
                    {
                        await StockCmd.BuddyAttack(choiceContext, buddy, enemy, 6m);
                    }
                }

                if (furnace.HasDisc(BossDiscId.KnowledgeDemon))
                {
                    await CardPileCmd.Draw(choiceContext, 2m, Owner);
                }

                if (furnace.HasDisc(BossDiscId.TheInsatiable) && damageResults.Any(r => r.WasTargetKilled))
                {
                    await CreatureCmd.Heal(Owner.Creature, 4m);
                }
            }

            if (wallBlock > 0)
            {
                await CreatureCmd.GainBlock(Owner.Creature, wallBlock, ValueProp.Unpowered, null);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars["VulnerablePower"].UpgradeValueBy(2m);
    }
}
