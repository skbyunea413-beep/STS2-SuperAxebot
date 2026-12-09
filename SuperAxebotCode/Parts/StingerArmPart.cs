using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Parts;

/// <summary>Stinger arm (the Hunter Killer's barbed tail on the axe arm): Strikes leave their target Poisoned.</summary>
public sealed class StingerArmPart : AxebotPart
{
    public const int Venom = 2;

    public override PartSlot Slot => PartSlot.Strike;
    public override AxebotRig.Graft Graft => WorkshopGrafts.HunterTail;
    public override PartRarity Rarity => PartRarity.Uncommon;

    public override bool HasExtraCardText => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<PoisonPower>()];

    public override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay? cardPlay)
    {
        foreach (Creature target in ResolveAttackTargets(cardPlay))
        {
            await PowerCmd.Apply<PoisonPower>(choiceContext, target, Venom, Card.Owner.Creature, Card);
        }
    }
}
