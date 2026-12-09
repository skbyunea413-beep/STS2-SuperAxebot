using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Parts;

/// <summary>Spike arm (the Stabbot's spike on the axe arm): Strikes leave their target Vulnerable.</summary>
public sealed class SpikeArmPart : AxebotPart
{
    public override PartSlot Slot => PartSlot.Strike;
    public override AxebotRig.Graft Graft => WorkshopGrafts.StabbotSpike;
    public override PartRarity Rarity => PartRarity.Rare;

    public override bool HasExtraCardText => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<VulnerablePower>()];

    public override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay? cardPlay)
    {
        foreach (Creature target in ResolveAttackTargets(cardPlay))
        {
            await PowerCmd.Apply<VulnerablePower>(choiceContext, target, 1m, Card.Owner.Creature, Card);
        }
    }
}
