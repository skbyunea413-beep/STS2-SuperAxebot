using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using SuperAxebot.SuperAxebotCode.Cards.Basic;
using SuperAxebot.SuperAxebotCode.Powers;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Parts;

/// <summary>Lantern arm (one of the Torch Head Amalgam's lanterns on the hammer arm): each Defend stokes the
/// furnace, so the Great Eruption hits a little harder for the rest of the fight.</summary>
public sealed class LanternArmPart : AxebotPart
{
    public const int Charge = 2;

    public override PartSlot Slot => PartSlot.Defend;
    public override AxebotRig.Graft Graft => WorkshopGrafts.AmalgamLantern;
    public override PartRarity Rarity => PartRarity.Uncommon;

    public override bool HasExtraCardText => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromCard<GreatEruptionCard>()];

    public override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay? cardPlay)
    {
        await PowerCmd.Apply<FurnaceChargePower>(choiceContext, Card.Owner.Creature, Charge, Card.Owner.Creature, Card);
    }
}
