using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.HoverTips;

namespace SuperAxebot.SuperAxebotCode.Powers;

/// <summary>역장 변환기 (Field Converter): Whenever your Barrier fades or breaks, gain Block equal to its value (per stack).</summary>
public sealed class FieldConverterPower : SuperAxebotPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<BarrierPower>()];

    public void Pulse() => Flash();
}
