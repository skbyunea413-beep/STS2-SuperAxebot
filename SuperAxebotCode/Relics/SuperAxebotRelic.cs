using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Utils;
using SuperAxebot.SuperAxebotCode.Character;
using SuperAxebot.SuperAxebotCode.Extensions;
using Godot;

namespace SuperAxebot.SuperAxebotCode.Relics;

[Pool(typeof(SuperAxebotRelicPool))]
public abstract class SuperAxebotRelic : CustomRelicModel
{
    public override string PackedIconPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".RelicImagePath();
    protected override string PackedIconOutlinePath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}_outline.png".RelicImagePath();
    protected override string BigIconPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".BigRelicImagePath();
}