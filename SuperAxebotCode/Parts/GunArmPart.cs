using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Parts;

/// <summary>Gun arm (the Turret Operator's gun on the axe arm): each Strike also sprays every enemy, for a
/// little damage of its own that nothing adds to.</summary>
public sealed class GunArmPart : AxebotPart
{
    public const int Damage = 2;

    public override PartSlot Slot => PartSlot.Strike;
    public override AxebotRig.Graft Graft => WorkshopGrafts.TurretGun;
    public override PartRarity Rarity => PartRarity.Uncommon;

    public override bool HasExtraCardText => true;

    public override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay? cardPlay)
    {
        List<Creature> enemies = Card.Owner.Creature.CombatState?.HittableEnemies.ToList() ?? [];
        foreach (Creature enemy in enemies)
        {
            if (enemy.IsAlive)
            {
                await CreatureCmd.Damage(choiceContext, enemy, Damage, ValueProp.Unpowered, Card.Owner.Creature, null, null);
            }
        }
    }
}
