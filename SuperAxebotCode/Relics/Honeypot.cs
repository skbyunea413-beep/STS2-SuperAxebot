using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using SuperAxebot.SuperAxebotCode.Commands;
using SuperAxebot.SuperAxebotCode.Companions;

namespace SuperAxebot.SuperAxebotCode.Relics;

/// <summary>
/// 꿀단지 (Honeypot): Event relic from the Hive's Honeycomb Furnace event. Whenever your Reserve Axebot is
/// destroyed, heal 2 HP: the honey its furnace was filled with spills out.
/// </summary>
public sealed class Honeypot : SuperAxebotRelic, IAxebotAfterDeathListener
{
    public const int HealAmount = 2;

    public override RelicRarity Rarity => RelicRarity.Event;

    public async Task OnCreatureDiedAsync(PlayerChoiceContext choiceContext, Creature creature,
        bool wasRemovalPrevented, float deathAnimLength)
    {
        if (!CombatManager.Instance.IsInProgress || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        if (creature.Monster is not AxebotBuddy || creature.PetOwner != Owner || !Owner.Creature.IsAlive)
        {
            return;
        }

        Flash();
        await CreatureCmd.Heal(Owner.Creature, HealAmount);
    }
}
