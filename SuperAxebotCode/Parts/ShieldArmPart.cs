using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Parts;

/// <summary>Shield arm (the Guardbot's shield on the hammer arm): Defends block more.</summary>
public sealed class ShieldArmPart : AxebotPart
{
    public const int Bonus = 4;

    public override PartSlot Slot => PartSlot.Defend;
    public override AxebotRig.Graft Graft => WorkshopGrafts.GuardbotShield;
    public override PartRarity Rarity => PartRarity.Rare;

    public override decimal EnchantBlockAdditive(decimal originalBlock) => Bonus;
}
