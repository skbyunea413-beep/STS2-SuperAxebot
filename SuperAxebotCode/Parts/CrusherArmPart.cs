using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Enchantments;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using SuperAxebot.SuperAxebotCode.Cards.Token;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Parts;

/// <summary>Crusher arm (the Kaiser Crab's crushing claw on the hammer arm): first time this card is played each combat, add 1 Scrap to your Hand.</summary>
public sealed class CrusherArmPart : AxebotPart
{
    public override PartSlot Slot => PartSlot.Defend;
    public override AxebotRig.Graft Graft => WorkshopGrafts.CrabClaw;
    public override PartRarity Rarity => PartRarity.Uncommon;
    public override bool OncePerCard => true;

    public override bool HasExtraCardText => true;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromCard<Scrap>()];

    public override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay? cardPlay)
    {
        if (Status != EnchantmentStatus.Normal)
        {
            return;
        }

        Status = EnchantmentStatus.Disabled;
        if (Card.Owner.Creature.CombatState is { } combatState)
        {
            await CardPileCmd.AddGeneratedCardToCombat(
                combatState.CreateCard<Scrap>(Card.Owner), PileType.Hand, Card.Owner);
        }
    }
}
