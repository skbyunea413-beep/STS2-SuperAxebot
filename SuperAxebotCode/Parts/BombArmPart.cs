using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Parts;

/// <summary>Bomb arm (the Magi Knight's bomb on the hammer arm): the Axebot guards with a live bomb, so for the
/// rest of the turn whoever attacks it is hurt back (the game's own Flame Barrier).</summary>
public sealed class BombArmPart : AxebotPart
{
    public const int Blast = 2;

    public override PartSlot Slot => PartSlot.Defend;
    public override AxebotRig.Graft Graft => WorkshopGrafts.MagiBomb;
    public override PartRarity Rarity => PartRarity.Uncommon;

    public override bool HasExtraCardText => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<FlameBarrierPower>()];

    public override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay? cardPlay)
    {
        await PowerCmd.Apply<FlameBarrierPower>(choiceContext, Card.Owner.Creature, Blast, Card.Owner.Creature, Card);
    }
}
