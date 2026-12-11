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

namespace SuperAxebot.SuperAxebotCode.Cards.Token;

/// <summary>
/// 감마선 대분화 (Gamma-Ray Eruption): Cosmic Form Great Eruption — deals 10 (13+) damage 2 times to ALL enemies
/// and applies 4 (6+) Vulnerable. Inherits Furnace Charge, Boss Discs, Double Eruption, and Furnace Wall synergies.
/// </summary>
public sealed class GammaRayEruption() : SuperAxebotCard(2, CardType.Attack, CardRarity.Token, TargetType.AllEnemies)
{
    public override bool CanBeGeneratedInCombat => false;
    public override bool CanBeGeneratedByModifiers => false;
    public override bool GainsBlock => FurnaceWallAmount > 0
        || (IsMutable && Owner?.Relics.OfType<SuperheatedFurnace>().FirstOrDefault()?.HasDisc(BossDiscId.EmperorCrab) == true);

    private int FurnaceWallAmount => IsMutable && Owner != null ? Owner.Creature.GetPowerAmount<FurnaceWallPower>() : 0;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(10m, ValueProp.Move),
        new IntVar("HitCount", 2m),
        new PowerVar<VulnerablePower>(4m),
        new EruptionExtrasVar()
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<VulnerablePower>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState == null)
        {
            return;
        }

        SuperheatedFurnace? furnace = Owner.Relics.OfType<SuperheatedFurnace>().FirstOrDefault();
        int triggers = 1 + Owner.Creature.GetPowerAmount<DoubleEruptionPower>();

        bool applyArms = furnace?.AppliesArmsToEruption == true;
        AxebotPart? strikeArm = applyArms ? PartInstaller.Docked(Owner, PartSlot.Strike) : null;
        AxebotPart? defendArm = applyArms ? PartInstaller.Docked(Owner, PartSlot.Defend) : null;

        // Boss Disc, Primordial Furnace, and Furnace Charge damage boosts are applied via ModifyDamageAdditive.
        decimal baseDamage = DynamicVars.Damage.BaseValue;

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

                if (furnace.HasDisc(BossDiscId.CeremonialBeast))
                {
                    await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
                }

                if (furnace.HasDisc(BossDiscId.KnowledgeDemon))
                {
                    await CardPileCmd.Draw(choiceContext, 2m, Owner);
                    await PlayerCmd.GainEnergy(1, Owner);
                }

                if (furnace.HasDisc(BossDiscId.TheInsatiable) && damageResults.Any(r => r.WasTargetKilled))
                {
                    await CreatureCmd.Heal(Owner.Creature, 4m);
                }

                if (furnace.HasDisc(BossDiscId.EmperorCrab))
                {
                    await CreatureCmd.GainBlock(Owner.Creature, 6m, ValueProp.Move, cardPlay);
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
        DynamicVars.Damage.UpgradeValueBy(3m);
        DynamicVars["VulnerablePower"].UpgradeValueBy(2m);
    }
}
