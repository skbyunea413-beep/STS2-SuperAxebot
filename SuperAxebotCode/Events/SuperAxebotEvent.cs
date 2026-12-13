using BaseLib.Abstracts;
using BaseLib.Extensions;
using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Runs;
using SuperAxebot.SuperAxebotCode.Extensions;

namespace SuperAxebot.SuperAxebotCode.Events;

/// <summary>
/// Base class for SuperAxebot-exclusive events.
/// Restricts spawning to solo Axebot or all-Axebot parties and uses a vanilla event portrait
/// until custom event art is placed at <c>SuperAxebot/images/events/&lt;entry&gt;.png</c>.
/// </summary>
public abstract class SuperAxebotEvent : CustomEventModel
{
    protected virtual string FallbackVanillaPortrait => "trash_heap";

    public override string? CustomInitialPortraitPath
    {
        get
        {
            string local = $"events/{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".ImagePath();
            return ResourceLoader.Exists(local)
                ? local
                : ImageHelper.GetImagePath($"events/{FallbackVanillaPortrait}.png");
        }
    }

    public override bool IsAllowed(IRunState runState) => AxebotParty.Allows(runState);

    /// <summary>
    /// Builds an event option localization key using <c>Id.Entry</c> (which includes the mod prefix
    /// <c>SUPERAXEBOT-</c>), avoiding vanilla <see cref="MegaCrit.Sts2.Core.Models.EventModel.InitialOptionKey"/>
    /// which omits the mod prefix.
    /// </summary>
    protected string ModOptionKey(string optionName, string pageKey = "INITIAL") =>
        $"{Id.Entry}.pages.{pageKey}.options.{optionName}";
}
