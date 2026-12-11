using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Cards.Basic;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Cards.Common;

/// <summary>화력 분사 (Thermal Spray): Deal 7 (10+) damage to ALL enemies and empower Great Eruption by 4 (6+).</summary>
public sealed class ThermalSpray() : SuperAxebotCard(1, CardType.Attack, CardRarity.Common, TargetType.AllEnemies)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(7m, ValueProp.Move), new PowerVar<FurnaceChargePower>(4m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromCard<GreatEruptionCard>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState!)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
        await PowerCmd.Apply<FurnaceChargePower>(choiceContext, Owner.Creature,
            DynamicVars["FurnaceChargePower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
        DynamicVars["FurnaceChargePower"].UpgradeValueBy(2m);
    }
}
