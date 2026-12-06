using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Relics;

/// <summary>고전압 코일 (High-Voltage Coil): Rare relic — whenever your Barrier negates an attack, deal 5 damage to the attacker.</summary>
public sealed class HighVoltageCoil : SuperAxebotRelic, IBarrierListener
{
    public const int CounterDamage = 5;

    public override RelicRarity Rarity => RelicRarity.Rare;
    public override int MerchantCost => 275;

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<BarrierPower>()];

    public async Task OnBarrierBlocked(PlayerChoiceContext choiceContext, Creature owner, Creature? dealer)
    {
        if (owner != Owner.Creature || dealer is not { IsAlive: true })
        {
            return;
        }

        Flash();
        await CreatureCmd.Damage(choiceContext, dealer, CounterDamage, ValueProp.Unpowered, owner);
    }

    public Task OnBarrierBroken(PlayerChoiceContext choiceContext, Creature owner, Creature? dealer, int brokenThreshold)
    {
        return Task.CompletedTask;
    }
}
