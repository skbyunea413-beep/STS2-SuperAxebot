using BaseLib.Abstracts;
using BaseLib.Extensions;
using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Runs;
using SuperAxebot.SuperAxebotCode.Character;
using SuperAxebot.SuperAxebotCode.Extensions;
using SuperAxebot.SuperAxebotCode.Relics;

namespace SuperAxebot.SuperAxebotCode.Events;

/// <summary>
/// Base class for SuperAxebot-exclusive events.
/// Automatically restricts spawning to runs containing Axebot and falls back cleanly to a vanilla event portrait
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

    protected static bool HasAxebotPlayer(IRunState runState) =>
        runState.Players.Any(p => p.Character is AxebotCharacter || p.Relics.OfType<SuperheatedFurnace>().Any());

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Count == 1 && HasAxebotPlayer(runState);

    /// <summary>
    /// Builds an event option localization key using <c>Id.Entry</c> (which includes the mod prefix
    /// <c>SUPERAXEBOT-</c>), avoiding vanilla <see cref="MegaCrit.Sts2.Core.Models.EventModel.InitialOptionKey"/>
    /// which omits the mod prefix.
    /// </summary>
    protected string ModOptionKey(string optionName, string pageKey = "INITIAL") =>
        $"{Id.Entry}.pages.{pageKey}.options.{optionName}";
}
