using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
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

    public override decimal ModifyHpLostBeforeOsty(Creature target, decimal amount, ValueProp props, Creature? dealer,
        CardModel? cardSource)
    {
        if (target == Owner && _buddyInterceptedDeath)
        {
            Flash();
            return 0m;
        }

        return amount;
    }

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Side)
        {
            await PowerCmd.Remove(this);
        }
    }
}
