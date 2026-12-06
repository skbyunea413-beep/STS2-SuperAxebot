using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Players;
using SuperAxebot.SuperAxebotCode.Extensions;
using SuperAxebot.SuperAxebotCode.Relics;
using SuperAxebot.SuperAxebotCode.Workshop;

namespace SuperAxebot.SuperAxebotCode.RestSite;

/// <summary>
/// The rest site's "Modify" option: opens the workshop screen to swap any arm parts collected during this run,
/// change collected heads, and customize paint. New arm parts are now acquired through events/relics rather than
/// Rest Sites, so opening the workshop never consumes the Rest Site action.
/// </summary>
public sealed class ModifyRestSiteOption(Player owner) : CustomRestSiteOption(owner)
{
    public const string Id = "SUPERAXEBOT_MODIFY";

    public override string OptionId => Id;

    public override string CustomIconPath => "ui/option_modify.png".ImagePath();

    public override bool IsEnabled => Furnace != null;

    private SuperheatedFurnace? Furnace => Owner.Relics.OfType<SuperheatedFurnace>().FirstOrDefault();

    public override async Task<bool> OnSelect()
    {
        if (Furnace is not { } furnace)
        {
            return false;
        }

        await WorkshopFlow.Open(Owner, furnace, newPart: null);
        return false;
    }
}
