using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using SuperAxebot.SuperAxebotCode.Commands;
using SuperAxebot.SuperAxebotCode.Companions;

namespace SuperAxebot.SuperAxebotCode.Relics;

/// <summary>자동 재조립기 (Auto-Reassembler): Rare relic — the first time your Reserve Axebot dies each combat, Stock 10.</summary>
public sealed class AutoReassembler : SuperAxebotRelic, IAxebotAfterDeathListener
{
    public const int StockAmount = 10;

    private bool _usedThisCombat;

    public override RelicRarity Rarity => RelicRarity.Rare;
    public override int MerchantCost => 300;

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip()];

    private bool UsedThisCombat
    {
        get => _usedThisCombat;
        set
        {
            if (_usedThisCombat == value)
            {
                return;
            }

            AssertMutable();
            _usedThisCombat = value;
            Status = value ? RelicStatus.Disabled : RelicStatus.Normal;
        }
    }

    public override Task BeforeCombatStart()
    {
        UsedThisCombat = false;
        return Task.CompletedTask;
    }

    public async Task OnCreatureDiedAsync(PlayerChoiceContext choiceContext, Creature creature,
        bool wasRemovalPrevented, float deathAnimLength)
    {
        if (!CombatManager.Instance.IsInProgress || CombatManager.Instance.IsOverOrEnding || UsedThisCombat)
        {
            return;
        }

        if (creature.Monster is not AxebotBuddy || creature.PetOwner != Owner || !Owner.Creature.IsAlive)
        {
            return;
        }

        UsedThisCombat = true;
        Flash();
        await StockCmd.Stock(choiceContext, Owner, StockAmount, this);
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        UsedThisCombat = false;
        return Task.CompletedTask;
    }
}
