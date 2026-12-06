using MegaCrit.Sts2.Core.Entities.Powers;

namespace SuperAxebot.SuperAxebotCode.Powers;

/// <summary>Great Eruption targets ALL enemies for the rest of combat.</summary>
public sealed class WideEruptionPower : SuperAxebotPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
}
