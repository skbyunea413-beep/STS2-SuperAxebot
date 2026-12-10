using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Enchantments;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Parts;

/// <summary>Raider Axe arm (the Axe Raider's axe on the axe arm): first time this card is played each combat, +2 damage.</summary>
public sealed class AxeArmPart : AxebotPart
{
    public const int Bonus = 2;

    public override PartSlot Slot => PartSlot.Strike;
    public override AxebotRig.Graft Graft => WorkshopGrafts.RaiderAxe;
    public override bool OncePerCard => true;

    public override decimal EnchantDamageAdditive(decimal originalDamage, ValueProp props)
    {
        return Status == EnchantmentStatus.Normal && props.IsPoweredAttack() ? Bonus : 0m;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card == Card)
        {
            Status = EnchantmentStatus.Disabled;
        }

        return Task.CompletedTask;
    }
}
