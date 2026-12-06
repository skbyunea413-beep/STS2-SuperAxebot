using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using SuperAxebot.SuperAxebotCode.Cards.Rare;

namespace SuperAxebot.SuperAxebotCode.Powers;

/// <summary>블랙홀 형상 (Black Hole Form): Marker power indicating Cosmic Form is active this combat.</summary>
public sealed class BlackHoleFormPower : SuperAxebotPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    public override async Task AfterCardGeneratedForCombat(CardModel card, MegaCrit.Sts2.Core.Entities.Players.Player? creator)
    {
        if (Owner.Player != null && card.Owner == Owner.Player)
        {
            await BlackHoleForm.TransformIfEligible(Owner.Player, card);
        }
    }
}
