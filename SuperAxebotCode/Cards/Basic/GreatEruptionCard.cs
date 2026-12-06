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
using SuperAxebot.SuperAxebotCode.Parts;
using SuperAxebot.SuperAxebotCode.Powers;
using SuperAxebot.SuperAxebotCode.Relics;

namespace SuperAxebot.SuperAxebotCode.Cards.Basic;

/// <summary>
/// 대분화 (Great Eruption): Starts as a 2-cost Attack dealing 8 damage and applying 2 Vulnerable, and grows
/// throughout combat and the run via powers, parts, and Boss Discs stored in the Superheated Furnace.
/// </summary>
public sealed class GreatEruptionCard() : SuperAxebotCard(2, CardType.Attack, CardRarity.Basic, TargetType.AnyEnemy)
{
    public override TargetType TargetType => HasWideEruption ? TargetType.AllEnemies : TargetType.AnyEnemy;

    public override bool GainsBlock => FurnaceWallAmount > 0;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move),
        new PowerVar<VulnerablePower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    private bool HasWideEruption => IsMutable && Owner?.Creature.HasPower<WideEruptionPower>() == true;
    private int FurnaceWallAmount => IsMutable && Owner != null ? Owner.Creature.GetPowerAmount<FurnaceWallPower>() : 0;
    private SuperheatedFurnace? Furnace => IsMutable ? Owner?.Relics.OfType<SuperheatedFurnace>().FirstOrDefault() : null;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        SuperheatedFurnace? furnace = Furnace;
        bool isWide = HasWideEruption;
        int repeats = 1
            + Owner.Creature.GetPowerAmount<DoubleEruptionPower>()
            + (furnace?.HasDisc(BossDiscId.EmperorCrab) == true ? 1 : 0);

        bool applyArms = furnace?.AppliesArmsToEruption == true;
        AxebotPart? strikeArm = applyArms ? PartInstaller.Docked(Owner, PartSlot.Strike) : null;
        AxebotPart? defendArm = applyArms ? PartInstaller.Docked(Owner, PartSlot.Defend) : null;

        decimal baseDamage = DynamicVars.Damage.BaseValue;
        if (strikeArm is ProngArmPart)
        {
            baseDamage += ProngArmPart.Bonus;
        }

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
                // Doubles Strength scaling by adding Strength once more before AttackCommand applies it.
                int str = Owner.Creature.GetPowerAmount<StrengthPower>();
                if (str > 0)
                {
                    baseDamage += str;
                }
            }
        }

        for (int i = 0; i < repeats; i++)
        {
            Creature? aim = isWide ? null : cardPlay.Target;
            if (!isWide && (aim == null || !aim.IsAlive))
            {
                aim = CombatState?.HittableEnemies.FirstOrDefault();
                if (aim == null)
                {
                    break;
                }
            }

            if (isWide)
            {
                // The ordinary move, swept along the row: the beam is 대 분 화!'s alone.
                await AxebotMoveCmd.GreatEruptionAll(Owner.Creature, CombatState?.HittableEnemies ?? []);
            }
            else
            {
                await AxebotMoveCmd.GreatEruption(Owner.Creature, aim);
            }

            List<Creature> victims = isWide
                ? (CombatState?.HittableEnemies.ToList() ?? [])
                : (aim != null ? [aim] : []);

            if (victims.Count == 0)
            {
                break;
            }

            bool unblockable = furnace?.HasDisc(BossDiscId.SoulFysh) == true;
            IEnumerable<DamageResult> damageResults;
            if (unblockable)
            {
                damageResults = await CompatCmd.DamageMany(choiceContext, victims, baseDamage,
                    ValueProp.Move | ValueProp.Unblockable, Owner.Creature, this, cardPlay);
            }
            else
            {
                AttackCommand attack = DamageCmd.Attack(baseDamage)
                    .FromCard(this, cardPlay)
                    .WithHitFx("vfx/vfx_attack_blunt");
                attack = isWide
                    ? attack.TargetingAllOpponents(CombatState!)
                    : attack.Targeting(aim!);
                AttackCommand executed = await attack.Execute(choiceContext);
                damageResults = executed.Results.SelectMany(list => list);
            }

            // Base effect: Vulnerable 2 (3+) + Spike Arm (+1 Vulnerable with Primordial Furnace)
            List<Creature> aliveVictims = victims.Where(v => v.IsAlive).ToList();
            if (aliveVictims.Count > 0)
            {
                decimal vuln = DynamicVars["VulnerablePower"].BaseValue + (strikeArm is SpikeArmPart ? 1m : 0m);
                await PowerCmd.Apply<VulnerablePower>(choiceContext, aliveVictims, vuln, Owner.Creature, this);
            }

            if (defendArm is ShieldArmPart)
            {
                await CreatureCmd.GainBlock(Owner.Creature, ShieldArmPart.Bonus, ValueProp.Move, cardPlay);
            }

            if (defendArm is SpeakerArmPart && CombatState is { HittableEnemies.Count: > 0 })
            {
                await PowerCmd.Apply<WeakPower>(choiceContext, CombatState.HittableEnemies, 1m, Owner.Creature, this);
            }

            // Boss Disc payloads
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
                    Creature? buddyTarget = aliveVictims.FirstOrDefault();
                    if (buddyTarget != null)
                    {
                        await StockCmd.BuddyAttack(choiceContext, buddy, buddyTarget, 6m, this, cardPlay);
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

            int wallBlock = FurnaceWallAmount;
            if (wallBlock > 0)
            {
                await CreatureCmd.GainBlock(Owner.Creature, wallBlock, ValueProp.Move, cardPlay);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars["VulnerablePower"].UpgradeValueBy(1m);
    }
}
