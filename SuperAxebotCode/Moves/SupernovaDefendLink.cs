using HarmonyLib;
using SuperAxebot.SuperAxebotCode.Cards.Token;

namespace SuperAxebot.SuperAxebotCode.Moves;

/// <summary>
/// Starts <see cref="AxebotMoveCmd.SupernovaDefend"/> when 초신성 수비 (<see cref="SupernovaDefend"/>) is
/// played, from the outside, so that the card itself did not have to be changed. The light is only started:
/// the card goes on at once and gives its block while the light spreads. This stands in for one line at the
/// top of the card's <c>OnPlay</c> (<c>AxebotMoveCmd.SupernovaDefend(Owner.Creature);</c>); once the card has
/// it, delete this file.
/// </summary>
[HarmonyPatch(typeof(SupernovaDefend), "OnPlay")]
public static class SupernovaDefendLink
{
    public static void Prefix(SupernovaDefend __instance)
    {
        try
        {
            AxebotMoveCmd.SupernovaDefend(__instance.Owner.Creature);
        }
        catch (Exception exception)
        {
            // The show is only a show: the card does what it does without it.
            MainFile.Logger.Warn($"초신성 수비's light could not be played: {exception.Message}");
        }
    }
}
