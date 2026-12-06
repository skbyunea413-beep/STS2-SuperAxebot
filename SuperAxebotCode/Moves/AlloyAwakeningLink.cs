using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using SuperAxebot.SuperAxebotCode.Cards.Rare;

namespace SuperAxebot.SuperAxebotCode.Moves;

/// <summary>
/// Plays <see cref="AxebotMoveCmd.AlloyAwakening"/> when 초합금 장갑 (<see cref="SuperAlloy"/>) is played,
/// from the outside, so that the card itself did not have to be changed: the gems circle, the card does what
/// it does at the flash, and the pose is held before the next card goes. This stands in for two lines in the
/// card (<c>await AxebotMoveCmd.AlloyAwakening(Owner.Creature);</c> before the power and
/// <c>await AxebotMoveCmd.AlloyAwakeningDone(Owner.Creature);</c> after it); once the card has them, delete
/// this file.
/// </summary>
[HarmonyPatch(typeof(SuperAlloy), "OnPlay")]
public static class AlloyAwakeningLink
{
    private static readonly MethodInfo? Play = AccessTools.Method(typeof(SuperAlloy), "OnPlay");

    // Set for the one call in which the card's own code is run from here, so that call is let through.
    private static bool _passing;

    public static bool Prefix(SuperAlloy __instance, PlayerChoiceContext choiceContext, CardPlay cardPlay, ref Task __result)
    {
        if (_passing || Play == null)
        {
            return true;
        }

        __result = WithTheShow(__instance, choiceContext, cardPlay);
        return false;
    }

    private static async Task WithTheShow(SuperAlloy card, PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        try
        {
            await AxebotMoveCmd.AlloyAwakening(card.Owner.Creature);
        }
        catch (Exception exception)
        {
            // The show is only a show: the card does what it does without it.
            MainFile.Logger.Warn($"초합금 장갑's move could not be played: {exception.Message}");
        }

        await TheCardItself(card, choiceContext, cardPlay);

        try
        {
            await AxebotMoveCmd.AlloyAwakeningDone(card.Owner.Creature);
        }
        catch (Exception exception)
        {
            MainFile.Logger.Warn($"초합금 장갑's move could not be waited out: {exception.Message}");
        }
    }

    private static Task TheCardItself(SuperAlloy card, PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        _passing = true;
        try
        {
            // The call comes back at the card's first wait, by which time the prefix above has let it through.
            return (Task)Play!.Invoke(card, [choiceContext, cardPlay])!;
        }
        catch (TargetInvocationException exception) when (exception.InnerException != null)
        {
            return Task.FromException(exception.InnerException);
        }
        finally
        {
            _passing = false;
        }
    }
}
