using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Parts;

/// <summary>Flail arm (one of the Flail Knight's flails on the axe arm): each Strike also swings the balls into
/// an enemy picked at random, for a little damage of their own that nothing adds to.</summary>
public sealed class FlailArmPart : AxebotPart
{
    public const int Damage = 3;

    public override PartSlot Slot => PartSlot.Strike;
    public override AxebotRig.Graft Graft => WorkshopGrafts.KnightFlail;

    public override bool HasExtraCardText => true;

    public override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay? cardPlay)
    {
        List<Creature> enemies = Card.Owner.Creature.CombatState?.HittableEnemies.ToList() ?? [];
        if (enemies.Count == 0)
        {
            return;
        }

        Creature target = enemies[Card.Owner.RunState.Rng.CombatTargets.NextInt(enemies.Count)];
        await CreatureCmd.Damage(choiceContext, target, Damage, ValueProp.Unpowered, Card.Owner.Creature, null, null);
    }
}
