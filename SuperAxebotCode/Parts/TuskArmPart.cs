using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using SuperAxebot.SuperAxebotCode.Commands;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Parts;

/// <summary>Tusk arm (the Tracker Raider's boar head on the axe arm): if your companion is alive, it also hits the target for 2 damage.</summary>
public sealed class TuskArmPart : AxebotPart
{
    public const int BuddyDamage = 2;

    public override PartSlot Slot => PartSlot.Strike;
    public override AxebotRig.Graft Graft => WorkshopGrafts.BoarTusk;
    public override PartRarity Rarity => PartRarity.Uncommon;

    public override bool HasExtraCardText => true;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip()];

    public override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay? cardPlay)
    {
        if (StockCmd.GetAliveBuddy(Card.Owner) is not { } buddy)
        {
            return;
        }

        Creature? target = cardPlay?.Target is { IsAlive: true } aimed
            ? aimed
            : Card.Owner.Creature.CombatState?.HittableEnemies.FirstOrDefault();
        if (target != null)
        {
            await StockCmd.BuddyAttack(choiceContext, buddy, target, BuddyDamage, Card, cardPlay);
        }
    }
}
