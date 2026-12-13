using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using SuperAxebot.SuperAxebotCode.Moves;
using SuperAxebot.SuperAxebotCode.Moves.View;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Cards.Basic;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Cards.Rare;

/// <summary>최종 출력 (Final Output): X-cost AoE Attack dealing 5 (7+) damage X times and empowering Great Eruption by 3 (4+) per X.</summary>
public sealed class FinalOutput() : SuperAxebotCard(0, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
{
    private static readonly bool HitsCanBePaced = AccessTools.Method(typeof(AttackCommand), "BeforeDamage") != null;

    protected override bool HasEnergyCostX => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(5m, ValueProp.Move), new PowerVar<FurnaceChargePower>(3m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromCard<GreatEruptionCard>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int x = ResolveEnergyXValue();
        if (x <= 0 || CombatState == null)
        {
            return;
        }

        AttackCommand attack = DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(x)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_blunt");
        if (HitsCanBePaced && AxebotMoveCmd.BeginFinalOutput(Owner.Creature, CombatState.HittableEnemies, x) is { } moves)
        {
            await PlayRush(attack, choiceContext, moves, x);
        }
        else
        {
            await attack.Execute(choiceContext);
        }

        await PowerCmd.Apply<FurnaceChargePower>(choiceContext, Owner.Creature,
            DynamicVars["FurnaceChargePower"].BaseValue * x, Owner.Creature, this);
    }

    // Keep the hook out of OnPlay so other game versions can still execute the ordinary attack.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task PlayRush(AttackCommand attack, PlayerChoiceContext context, AxebotMoves moves, int count)
    {
        int hit = 0;
        try
        {
            attack.WithNoAttackerAnim().BeforeDamage(() => AxebotMoveCmd.FinalOutputHit(moves, hit++));
            await attack.Execute(context);
        }
        finally
        {
            AxebotMoveCmd.EndFinalOutput(moves, hit < count);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars["FurnaceChargePower"].UpgradeValueBy(1m);
    }
}
