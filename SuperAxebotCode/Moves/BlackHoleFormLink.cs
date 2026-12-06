using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using SuperAxebot.SuperAxebotCode.Cards.Rare;

namespace SuperAxebot.SuperAxebotCode.Moves;

/// <summary>
/// Plays <see cref="AxebotMoveCmd.BlackHoleForm"/> when 블랙홀 형상 (<see cref="BlackHoleForm"/>) is played,
/// from the outside, so that the card itself did not have to be changed: the Axebot is dragged down its own
/// furnace, the card does what it does as the black hole comes up where the head was, and the next card waits
/// for the arms. This stands in for two lines in the card
/// (<c>bool changed = await AxebotMoveCmd.BlackHoleForm(Owner.Creature);</c> before the power and
/// <c>if (changed) await AxebotMoveCmd.BlackHoleFormDone(Owner.Creature);</c> at the end); once the card has
/// them, delete this file.
/// </summary>
[HarmonyPatch(typeof(BlackHoleForm), "OnPlay")]
public static class BlackHoleFormLink
{
    private static readonly MethodInfo? Play = AccessTools.Method(typeof(BlackHoleForm), "OnPlay");

    // Set for the one call in which the card's own code is run from here, so that call is let through.
    private static bool _passing;

    public static bool Prefix(BlackHoleForm __instance, PlayerChoiceContext choiceContext, CardPlay cardPlay, ref Task __result)
    {
        if (_passing || Play == null)
        {
            return true;
        }

        __result = WithTheShow(__instance, choiceContext, cardPlay);
        return false;
    }

    private static async Task WithTheShow(BlackHoleForm card, PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        bool changed = false;
        try
        {
            changed = await AxebotMoveCmd.BlackHoleForm(card.Owner.Creature);
        }
        catch (Exception exception)
        {
            // The show is only a show: the card does what it does without it.
            MainFile.Logger.Warn($"블랙홀 형상's change could not be played: {exception.Message}");
        }

        await TheCardItself(card, choiceContext, cardPlay);

        if (!changed)
        {
            return;
        }

        try
        {
            await AxebotMoveCmd.BlackHoleFormDone(card.Owner.Creature);
        }
        catch (Exception exception)
        {
            MainFile.Logger.Warn($"블랙홀 형상's change could not be waited out: {exception.Message}");
        }
    }

    private static Task TheCardItself(BlackHoleForm card, PlayerChoiceContext choiceContext, CardPlay cardPlay)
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
