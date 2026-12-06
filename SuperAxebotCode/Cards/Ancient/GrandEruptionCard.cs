using Godot;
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
using SuperAxebot.SuperAxebotCode.Extensions;
using SuperAxebot.SuperAxebotCode.Moves;
using SuperAxebot.SuperAxebotCode.Parts;
using SuperAxebot.SuperAxebotCode.Powers;
using SuperAxebot.SuperAxebotCode.Relics;

namespace SuperAxebot.SuperAxebotCode.Cards.Ancient;

/// <summary>
/// 대 분 화! (the Ancient 대분화): what Orobas's Archaic Tooth makes of 대분화 (see
/// <see cref="GrandEruptionLinks"/>), as it makes Break of Bash. One beam through every enemy: 20 damage and
/// 3 Vulnerable to all of them for 2 energy (26 and 4 upgraded).
///
/// Everything that works on 대분화 works on this: the boss discs in the Superheated Furnace, and the powers
/// that count its uses or add to it. That part is <see cref="Basic.GreatEruptionCard"/>'s own code over again
/// (it is sealed and its targets are its own), so a change there has to be made here too.
///
/// The numbers are placeholders, and so is the picture (대분화's, until this card has one of its own).
/// </summary>
public sealed class GrandEruptionCard() : SuperAxebotCard(2, CardType.Attack, CardRarity.Ancient, TargetType.AllEnemies)
{
    private const string OwnPicture = "grand_eruption_card.png";
    private const string BorrowedPicture = "great_eruption_card.png";

    public override string PortraitPath => Picture("card_portraits").CardImagePath();

    public override string CustomPortraitPath => Picture("card_portraits", "big").BigCardImagePath();

    public override bool GainsBlock => FurnaceWallAmount > 0;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(20m, ValueProp.Move),
        new PowerVar<VulnerablePower>(3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    private int FurnaceWallAmount => IsMutable && Owner != null ? Owner.Creature.GetPowerAmount<FurnaceWallPower>() : 0;
    private SuperheatedFurnace? Furnace => IsMutable ? Owner?.Relics.OfType<SuperheatedFurnace>().FirstOrDefault() : null;

    /// <summary>This card's own picture if the mod has one, 대분화's if not.</summary>
    private static string Picture(params string[] folders) =>
        ResourceLoader.Exists(Path.Join([MainFile.ResPath, "images", .. folders, OwnPicture])) ? OwnPicture : BorrowedPicture;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        SuperheatedFurnace? furnace = Furnace;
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
                // Strength counts twice: once more here, before the attack adds it itself.
                int strength = Owner.Creature.GetPowerAmount<StrengthPower>();
                if (strength > 0)
                {
                    baseDamage += strength;
                }
            }
        }

        for (int i = 0; i < repeats; i++)
        {
            List<Creature> victims = CombatState?.HittableEnemies.ToList() ?? [];
            if (victims.Count == 0)
            {
                break;
            }

            await AxebotMoveCmd.GrandEruption(Owner.Creature, victims);

            IEnumerable<DamageResult> damageResults;
            if (furnace?.HasDisc(BossDiscId.SoulFysh) == true)
            {
                damageResults = await CompatCmd.DamageMany(choiceContext, victims, baseDamage,
                    ValueProp.Move | ValueProp.Unblockable, Owner.Creature, this, cardPlay);
            }
            else
            {
                AttackCommand executed = await DamageCmd.Attack(baseDamage)
                    .FromCard(this, cardPlay)
                    .WithHitFx("vfx/vfx_attack_blunt")
                    .TargetingAllOpponents(CombatState!)
                    .Execute(choiceContext);
                damageResults = executed.Results.SelectMany(list => list);
            }

            List<Creature> aliveVictims = victims.Where(victim => victim.IsAlive).ToList();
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

            // What the boss discs add, as on 대분화.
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

                if (furnace.HasDisc(BossDiscId.TheKin) && StockCmd.GetAliveBuddy(Owner) is { } buddy
                    && aliveVictims.FirstOrDefault() is { } buddyTarget)
                {
                    await StockCmd.BuddyAttack(choiceContext, buddy, buddyTarget, 6m, this, cardPlay);
                }

                if (furnace.HasDisc(BossDiscId.KnowledgeDemon))
                {
                    await CardPileCmd.Draw(choiceContext, 2m, Owner);
                }

                if (furnace.HasDisc(BossDiscId.TheInsatiable) && damageResults.Any(result => result.WasTargetKilled))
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
        DynamicVars.Damage.UpgradeValueBy(6m);
        DynamicVars["VulnerablePower"].UpgradeValueBy(1m);
    }
}
