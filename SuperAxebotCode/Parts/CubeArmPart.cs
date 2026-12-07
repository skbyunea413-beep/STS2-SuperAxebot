using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using SuperAxebot.SuperAxebotCode.Commands;
using SuperAxebot.SuperAxebotCode.Powers;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Parts;

/// <summary>Cube arm (the Cubex Construct on the hammer arm): each Defend raises Barrier by 2 (or creates Barrier 2).</summary>
public sealed class CubeArmPart : AxebotPart
{
    public const int Boost = 2;

    public override PartSlot Slot => PartSlot.Defend;
    public override AxebotRig.Graft Graft => WorkshopGrafts.CubexCube;
    public override PartRarity Rarity => PartRarity.Uncommon;

    public override bool HasExtraCardText => true;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<BarrierPower>()];

    public override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay? cardPlay)
    {
        await BarrierCmd.Raise(choiceContext, Card.Owner.Creature, Boost, Card.Owner.Creature, Card);
    }
}
