using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Commands;
using SuperAxebot.SuperAxebotCode.Companions;
using SuperAxebot.SuperAxebotCode.Extensions;

namespace SuperAxebot.SuperAxebotCode.Powers;

/// <summary>
/// 예비기 교체 (Hot Swap): Until your next turn, your companion intercepts ALL unblocked damage meant for you
/// (including unpowered and multi-hit damage after it falls protecting you).
/// </summary>
public sealed class HotSwapPower : SuperAxebotPower
{
    private bool _interceptedCurrentHit;
    private bool _buddyInterceptedDeath;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath => "shadow_protocol_power.png".PowerImagePath();
    public override string CustomBigIconPath => "shadow_protocol_power.png".BigPowerImagePath();
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip()];

    public override Creature ModifyUnblockedDamageTarget(Creature target, decimal amount, ValueProp props,
        Creature? dealer)
    {
        if (target == Owner && amount > 0m && Owner.Player != null && StockCmd.GetAliveBuddy(Owner.Player) is { } buddy)
        {
            _interceptedCurrentHit = true;
            return buddy;
        }

        return target;
    }

    public override Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target, DamageResult result,
        ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (_interceptedCurrentHit)
        {
            if (target.Monster is AxebotBuddy && target.PetOwner == Owner.Player && result.WasTargetKilled)
            {
                _buddyInterceptedDeath = true;
                Flash();
            }

            _interceptedCurrentHit = false;
        }

        return Task.CompletedTask;
    }

    internal bool HasBuddyInterceptedDeath => _buddyInterceptedDeath;

    internal void TriggerInterceptFlash() => Flash();

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Side)
        {
            await PowerCmd.Remove(this);
        }
    }
}

/// <summary>
/// Version-agnostic HP-loss clamp for <see cref="HotSwapPower"/>: works across Stable 0.111.0 / Beta 0.114.0
/// (9-param Hook.ModifyHpLost) and Beta 0.115.0+ (10-param Hook.ModifyHpLost with DamagePreviewTiming).
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.ModifyHpLost))]
internal static class HotSwapHpLossPatch
{
    private static void Postfix(Creature target, ref decimal __result)
    {
        if (__result > 0m && target.GetPower<HotSwapPower>() is { HasBuddyInterceptedDeath: true } hotSwap)
        {
            hotSwap.TriggerInterceptFlash();
            __result = 0m;
        }
    }
}
