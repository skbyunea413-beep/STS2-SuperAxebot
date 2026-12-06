using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Utils;
using Godot;
using MegaCrit.Sts2.Core.Helpers;
using SuperAxebot.SuperAxebotCode.Character;
using SuperAxebot.SuperAxebotCode.Extensions;

namespace SuperAxebot.SuperAxebotCode.Potions;

[Pool(typeof(SuperAxebotPotionPool))]
public abstract class SuperAxebotPotion : CustomPotionModel
{
    protected virtual string FallbackVanillaSprite => "fire_potion";

    public override string? CustomPackedImagePath
    {
        get
        {
            string local = Path.Join("potions", $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png").ImagePath();
            return ResourceLoader.Exists(local)
                ? local
                : ImageHelper.GetImagePath($"atlases/potion_atlas.sprites/{FallbackVanillaSprite}.tres");
        }
    }

    public override string? CustomPackedOutlinePath
    {
        get
        {
            string local = Path.Join("potions", $"{Id.Entry.RemovePrefix().ToLowerInvariant()}_outline.png").ImagePath();
            return ResourceLoader.Exists(local)
                ? local
                : ImageHelper.GetImagePath($"atlases/potion_outline_atlas.sprites/{FallbackVanillaSprite}.tres");
        }
    }
}
