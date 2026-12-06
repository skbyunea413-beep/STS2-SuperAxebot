using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Parts;

/// <summary>Prong arm (the Zapbot's prong on the axe arm): Strikes hit harder.</summary>
public sealed class ProngArmPart : AxebotPart
{
    public const int Bonus = 3;

    public override PartSlot Slot => PartSlot.Strike;
    public override AxebotRig.Graft Graft => WorkshopGrafts.ZapbotProng;
    public override PartRarity Rarity => PartRarity.Rare;

    public override decimal EnchantDamageAdditive(decimal originalDamage, ValueProp props)
    {
        return props.IsPoweredAttack() ? Bonus : 0m;
    }
}
