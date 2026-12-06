using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Commands;
using SuperAxebot.SuperAxebotCode.Moves;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>
/// 싱크로 킥 (Synchro Kick): Bond attack using the Synchro Kick animation (with cut-in and lethal finish blast).
/// Doubles damage and applies Vulnerable 2 if your companion is alive.
/// Shows the live final damage (including 2x Buddy bonus, Strength, Vigor, Weak, and target Vulnerable) via CalculatedDamage.
/// </summary>
public sealed class SynchroKick() : SuperAxebotCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(12m, ValueProp.Move),
        new CalculationBaseVar(12m),
        new ExtraDamageVar(12m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier((CardModel card, Creature? _) =>
            card.Owner != null && StockCmd.IsBuddyAlive(card.Owner) ? 1m : 0m),
        new PowerVar<VulnerablePower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<VulnerablePower>()];

    protected override bool ShouldGlowGoldInternal => IsMutable && Owner != null && StockCmd.IsBuddyAlive(Owner);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));

        Creature? buddy = StockCmd.GetAliveBuddy(Owner);
        bool hasBuddy = buddy != null;
        decimal damage = DynamicVars.CalculatedDamage.Calculate(cardPlay.Target);

        bool finish = false;
        if (hasBuddy && CombatState != null)
        {
            decimal preview = Hook.ModifyDamage(Owner.RunState, CombatState, cardPlay.Target, Owner.Creature,
                damage, ValueProp.Move, this, cardPlay, ModifyDamageHookType.All, CardPreviewMode.None, out _);
            finish = CompatCmd.WouldKill(Owner.RunState, CombatState, cardPlay.Target, preview, ValueProp.Move,
                Owner.Creature, this);
        }

        await AxebotMoveCmd.SynchroKick(Owner.Creature, buddy, cardPlay.Target, finish);

        if (cardPlay.Target.IsAlive)
        {
            await DamageCmd.Attack(damage)
                .FromCard(this, cardPlay)
                .Targeting(cardPlay.Target)
                .WithHitFx("vfx/vfx_attack_blunt")
                .Execute(choiceContext);
        }

        if (hasBuddy && cardPlay.Target.IsAlive)
        {
            await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target,
                DynamicVars["VulnerablePower"].BaseValue, Owner.Creature, this);
        }

        await AxebotMoveCmd.SynchroKickHome(Owner.Creature);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
        DynamicVars.CalculationBase.UpgradeValueBy(3m);
        DynamicVars.ExtraDamage.UpgradeValueBy(3m);
    }
}
