using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Parts;

/// <summary>Fist arm (the Punch Construct's fist on the hammer arm): Defends block a little more.</summary>
public sealed class FistArmPart : AxebotPart
{
    public const int Bonus = 2;

    public override PartSlot Slot => PartSlot.Defend;
    public override AxebotRig.Graft Graft => WorkshopGrafts.ConstructFist;

    public override decimal EnchantBlockAdditive(decimal originalBlock) => Bonus;
}
