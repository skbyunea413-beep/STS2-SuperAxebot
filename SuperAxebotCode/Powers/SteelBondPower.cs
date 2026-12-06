using MegaCrit.Sts2.Core.Entities.Powers;

namespace SuperAxebot.SuperAxebotCode.Powers;

/// <summary>강철 연대 (Steel Bond): Increases all companion attack damage by this power's amount.</summary>
public sealed class SteelBondPower : SuperAxebotPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
}
