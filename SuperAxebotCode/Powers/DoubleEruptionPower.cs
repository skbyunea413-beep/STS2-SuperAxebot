using MegaCrit.Sts2.Core.Entities.Powers;

namespace SuperAxebot.SuperAxebotCode.Powers;

/// <summary>Great Eruption triggers additional times equal to this power's amount.</summary>
public sealed class DoubleEruptionPower : SuperAxebotPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
}
