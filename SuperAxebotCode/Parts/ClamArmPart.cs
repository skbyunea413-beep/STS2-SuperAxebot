using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Parts;

/// <summary>Clam arm (the Sewer Clam's shell on the hammer arm): each Defend closes the shell a little further
/// (the game's own Plating).</summary>
public sealed class ClamArmPart : AxebotPart
{
    public const int Shell = 1;

    public override PartSlot Slot => PartSlot.Defend;
    public override AxebotRig.Graft Graft => WorkshopGrafts.ClamShell;
    public override PartRarity Rarity => PartRarity.Rare;

    public override bool HasExtraCardText => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<PlatingPower>()];

    public override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay? cardPlay)
    {
        await PowerCmd.Apply<PlatingPower>(choiceContext, Card.Owner.Creature, Shell, Card.Owner.Creature, Card);
    }
}
