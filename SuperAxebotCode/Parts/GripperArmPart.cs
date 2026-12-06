using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Parts;

/// <summary>Gripper arm (one of the Fabricator's grippers on the hammer arm): each Defend holds a little Block
/// over for the next turn.</summary>
public sealed class GripperArmPart : AxebotPart
{
    public const int Held = 2;

    public override PartSlot Slot => PartSlot.Defend;
    public override AxebotRig.Graft Graft => WorkshopGrafts.FabricatorGripper;

    public override bool HasExtraCardText => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<BlockNextTurnPower>()];

    public override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay? cardPlay)
    {
        await PowerCmd.Apply<BlockNextTurnPower>(choiceContext, Card.Owner.Creature, Held, Card.Owner.Creature, Card);
    }
}
