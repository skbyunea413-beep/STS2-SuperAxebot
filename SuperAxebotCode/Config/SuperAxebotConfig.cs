using BaseLib.Config;

namespace SuperAxebot.SuperAxebotCode.Config;

/// <summary>
/// BaseLib Mod Config for Super Axebot: lets players disable the mod at runtime (without restarting the game)
/// so they can immediately join vanilla or non-SuperAxebot multiplayer lobbies, and optionally prompts when
/// joining a friend's lobby while Super Axebot is active.
/// </summary>
public sealed class SuperAxebotConfig : SimpleModConfig
{
    private static bool _enabled = true;

    [ConfigHoverTip(true)]
    public static bool Enabled
    {
        get => _enabled;
        set => SetEnabled(value, warnIfSavedRun: true);
    }

    [ConfigHoverTip(true)]
    public static bool ShowJoinPrompt { get; set; } = true;

    internal static void DisableForJoin()
    {
        SetEnabled(false, warnIfSavedRun: false);
        if (ModConfigRegistry.Get<SuperAxebotConfig>() is { } config)
        {
            config.Save();
        }
    }

    private static void SetEnabled(bool value, bool warnIfSavedRun)
    {
        if (_enabled == value)
        {
            return;
        }

        _enabled = value;
        SuperAxebotToggle.Apply(warnIfSavedRun);
    }
}
