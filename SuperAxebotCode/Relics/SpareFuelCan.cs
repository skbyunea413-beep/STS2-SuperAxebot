using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using SuperAxebot.SuperAxebotCode.Cards.Basic;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Relics;

/// <summary>예비 연료통 (Spare Fuel Can): Common relic — at the start of combat, Great Eruption gains +6 damage.</summary>
public sealed class SpareFuelCan : SuperAxebotRelic
{
    public const int BonusDamage = 6;

    public override RelicRarity Rarity => RelicRarity.Common;
    public override int MerchantCost => 185;

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromCard<GreatEruptionCard>()];

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != CombatSide.Player || combatState.RoundNumber != 1)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<FurnaceChargePower>(new BlockingPlayerChoiceContext(), Owner.Creature, BonusDamage,
            Owner.Creature, null);
    }
}
