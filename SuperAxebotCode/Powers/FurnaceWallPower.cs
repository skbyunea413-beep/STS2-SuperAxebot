using MegaCrit.Sts2.Core.Entities.Powers;

namespace SuperAxebot.SuperAxebotCode.Powers;

/// <summary>Great Eruption also grants Block equal to this power's amount.</summary>
public sealed class FurnaceWallPower : SuperAxebotPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
}
