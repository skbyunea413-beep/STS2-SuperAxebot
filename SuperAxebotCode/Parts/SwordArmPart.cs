using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Parts;

/// <summary>Blade arm (the Mecha Knight's sword on the axe arm): Strikes hit a little harder.</summary>
public sealed class SwordArmPart : AxebotPart
{
    public const int Bonus = 2;

    public override PartSlot Slot => PartSlot.Strike;
    public override AxebotRig.Graft Graft => WorkshopGrafts.KnightSword;

    public override decimal EnchantDamageAdditive(decimal originalDamage, ValueProp props)
    {
        return props.IsPoweredAttack() ? Bonus : 0m;
    }
}
