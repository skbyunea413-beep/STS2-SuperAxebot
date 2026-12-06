using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Parts;

/// <summary>Crossbow arm (the Crossbow Raider's crossbow on the axe arm): each Strike also looses a bolt at the
/// enemy nearest to death, for a little damage of its own that nothing adds to.</summary>
public sealed class CrossbowArmPart : AxebotPart
{
    public const int Damage = 3;

    public override PartSlot Slot => PartSlot.Strike;
    public override AxebotRig.Graft Graft => WorkshopGrafts.RaiderCrossbow;
    public override PartRarity Rarity => PartRarity.Uncommon;

    public override bool HasExtraCardText => true;

    public override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay? cardPlay)
    {
        Creature? weakest = Card.Owner.Creature.CombatState?.HittableEnemies.Where(enemy => enemy.IsAlive).MinBy(enemy => enemy.CurrentHp);
        if (weakest != null)
        {
            await CreatureCmd.Damage(choiceContext, weakest, Damage, ValueProp.Unpowered, Card.Owner.Creature, null, null);
        }
    }
}
