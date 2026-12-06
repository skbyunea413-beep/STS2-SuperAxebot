using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Moves;

namespace SuperAxebot.SuperAxebotCode.Powers;

/// <summary>Implemented by powers that react when a Barrier negates or shatters from an attack.</summary>
public interface IBarrierListener
{
    Task OnBarrierBlocked(PlayerChoiceContext choiceContext, Creature owner, Creature? dealer);
    Task OnBarrierBroken(PlayerChoiceContext choiceContext, Creature owner, Creature? dealer, int brokenThreshold);
}

/// <summary>
/// 배리어 N: Until the start of your next turn, negates all incoming powered attack damage of N or less before
/// Block or Companion absorption. If a hit exceeds N, the Barrier shatters and blocks none of that hit.
/// </summary>
public sealed class BarrierPower : SuperAxebotPower
{
    private bool _blockedCurrentHit;
    private bool _broken;
    private int _lastAmount;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _lastAmount = Amount;
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount,
        Creature? applier, CardModel? cardSource)
    {
        if (power == this && Amount > 0)
        {
            _lastAmount = Amount;
        }

        return Task.CompletedTask;
    }

    public void Pulse() => Flash();

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Side)
        {
            if (Amount > 0 && Owner.GetPower<PhaseLeapPower>() is { } phaseLeap)
            {
                phaseLeap.MarkBarrierSurvived();
            }

            await PowerCmd.Remove(this);
        }
    }

    public override Task AfterModifyingDamageAmount(CardModel? cardSource)
    {
        _blockedCurrentHit = true;
        return Task.CompletedTask;
    }

    public override async Task BeforeDamageReceived(PlayerChoiceContext choiceContext, Creature target, decimal amount,
        ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target != Owner || !props.IsPoweredAttack())
        {
            return;
        }

        if (_blockedCurrentHit)
        {
            _blockedCurrentHit = false;
            Flash();
            AxebotMoveCmd.BarrierHit(Owner, dealer);
            foreach (IBarrierListener listener in GetListeners())
            {
                await listener.OnBarrierBlocked(choiceContext, Owner, dealer);
            }

            return;
        }

        if (amount > Amount)
        {
            int brokenThreshold = Amount;
            _broken = true;
            Flash();
            AxebotMoveCmd.BarrierBreak(Owner, dealer);
            foreach (IBarrierListener listener in GetListeners())
            {
                await listener.OnBarrierBroken(choiceContext, Owner, dealer, brokenThreshold);
            }

            await PowerCmd.Remove(this);
        }
    }

    private List<IBarrierListener> GetListeners()
    {
        List<IBarrierListener> listeners = [.. Owner.Powers.OfType<IBarrierListener>()];
        if (Owner.Player != null)
        {
            listeners.AddRange(Owner.Player.Relics.OfType<IBarrierListener>());
        }

        return listeners;
    }

    public override async Task AfterRemoved(Creature oldOwner)
    {
        if (!_broken)
        {
            AxebotMoveCmd.BarrierDown(oldOwner);
        }

        int lostAmount = Amount > 0 ? Amount : _lastAmount;
        if (lostAmount > 0 && oldOwner.IsAlive
            && oldOwner.GetPower<FieldConverterPower>() is { Amount: > 0 } converter)
        {
            converter.Pulse();
            await CreatureCmd.GainBlock(oldOwner, lostAmount * converter.Amount, ValueProp.Unpowered, null);
        }
    }
}

/// <summary>
/// Applies <see cref="BarrierPower"/> negation at the end of <see cref="Hook.ModifyDamage"/> (after all
/// additive/multiplicative/cap modifiers) so it works identically on both Stable 0.111.0 (which lacks
/// <c>ModifyDamageMultiplicativeLate</c>) and Beta 0.114.0+.
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.ModifyDamage))]
public static class BarrierModifyDamagePatch
{
    [HarmonyPostfix]
    public static void Postfix(
        Creature? target,
        ValueProp props,
        ModifyDamageHookType modifyDamageHookType,
        ref decimal __result,
        ref IEnumerable<AbstractModel> modifiers)
    {
        if (!modifyDamageHookType.HasFlag(ModifyDamageHookType.Multiplicative)
            || !props.IsPoweredAttack()
            || target == null
            || __result <= 0m)
        {
            return;
        }

        if (target.GetPower<BarrierPower>() is { Amount: > 0 } barrier && __result <= barrier.Amount)
        {
            __result = 0m;
            if (modifiers is List<AbstractModel> list)
            {
                list.Add(barrier);
            }
            else
            {
                modifiers = [.. modifiers, barrier];
            }
        }
    }
}
