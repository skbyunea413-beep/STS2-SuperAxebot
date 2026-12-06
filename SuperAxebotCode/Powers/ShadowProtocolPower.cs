using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Powers;

/// <summary>Shadow Partner style power: whenever you play a Strike while your buddy is alive, the buddy strikes too.</summary>
public sealed class ShadowProtocolPower : SuperAxebotPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner?.Creature != Owner || !cardPlay.Card.Tags.Contains(CardTag.Strike))
        {
            return;
        }

        if (Owner.Player == null || StockCmd.GetAliveBuddy(Owner.Player) is not { } buddy)
        {
            return;
        }

        Creature? target = cardPlay.Target is { IsAlive: true } t
            ? t
            : Owner.CombatState?.HittableEnemies.FirstOrDefault();
        if (target == null)
        {
            return;
        }

        Flash();
        await StockCmd.BuddyAttack(choiceContext, buddy, target, Amount);
    }
}
