using BaseLib.Abstracts;
using BaseLib.Extensions;
using SuperAxebot.SuperAxebotCode.Extensions;
using Godot;

namespace SuperAxebot.SuperAxebotCode.Powers;

public abstract class SuperAxebotPower : CustomPowerModel
{
    //Loads from SuperAxebot/images/powers/your_power.png
    public override string CustomPackedIconPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".PowerImagePath();
    public override string CustomBigIconPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".BigPowerImagePath();
}