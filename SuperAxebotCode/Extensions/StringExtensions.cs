using Godot;

namespace SuperAxebot.SuperAxebotCode.Extensions;

//Mostly utilities to get asset paths (always using Godot forward slashes for res:// cache hits).
public static class StringExtensions
{
    public static string ImagePath(this string path) => $"{MainFile.ResPath}/images/{path}";

    public static string CardImagePath(this string path)
    {
        string full = $"{MainFile.ResPath}/images/card_portraits/{path}";
        if (ResourceLoader.Exists(full)) return full;

        MainFile.Logger.Info("Could not find card image path: " + full);
        return $"{MainFile.ResPath}/images/card_portraits/card.png";
    }

    public static string BigCardImagePath(this string path)
    {
        string full = $"{MainFile.ResPath}/images/card_portraits/big/{path}";
        if (ResourceLoader.Exists(full)) return full;

        MainFile.Logger.Info("Could not find big card image path: " + full);
        return $"{MainFile.ResPath}/images/card_portraits/big/card.png";
    }

    public static string PowerImagePath(this string path)
    {
        string full = $"{MainFile.ResPath}/images/powers/{path}";
        if (ResourceLoader.Exists(full)) return full;

        MainFile.Logger.Info("Could not find power image path: " + full);
        return $"{MainFile.ResPath}/images/powers/power.png";
    }

    public static string BigPowerImagePath(this string path)
    {
        string full = $"{MainFile.ResPath}/images/powers/big/{path}";
        if (ResourceLoader.Exists(full)) return full;

        MainFile.Logger.Info("Could not find big power image path: " + full);
        return $"{MainFile.ResPath}/images/powers/big/power.png";
    }

    public static string RelicImagePath(this string path)
    {
        string full = $"{MainFile.ResPath}/images/relics/{path}";
        if (ResourceLoader.Exists(full)) return full;

        MainFile.Logger.Info("Could not find relic image path: " + full);
        return $"{MainFile.ResPath}/images/relics/relic.png";
    }

    public static string BigRelicImagePath(this string path)
    {
        string full = $"{MainFile.ResPath}/images/relics/big/{path}";
        if (ResourceLoader.Exists(full)) return full;

        MainFile.Logger.Info("Could not find big relic image path: " + full);
        return $"{MainFile.ResPath}/images/relics/big/relic.png";
    }

    public static string CharacterUiPath(this string path) => $"{MainFile.ResPath}/images/charui/{path}";
}