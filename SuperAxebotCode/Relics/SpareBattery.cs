using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Relics;

/// <summary>예비 배터리 (Spare Battery): Uncommon relic — at the start of each combat, Stock 5.</summary>
public sealed class SpareBattery : SuperAxebotRelic
{
    public const int StockAmount = 5;

    public override RelicRarity Rarity => RelicRarity.Uncommon;
    public override int MerchantCost => 225;

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip()];

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != CombatSide.Player || combatState.RoundNumber != 1)
        {
            return;
        }

        Flash();
        await StockCmd.Stock(new BlockingPlayerChoiceContext(), Owner, StockAmount, this);
    }
}
