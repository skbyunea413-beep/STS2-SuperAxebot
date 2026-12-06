using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using SuperAxebot.SuperAxebotCode.Cards.Token;

namespace SuperAxebot.SuperAxebotCode.Moves;

/// <summary>
/// Plays <see cref="AxebotMoveCmd.BlackHoleStrike"/> when 블랙홀 타격 (<see cref="BlackHoleStrike"/>) is
/// played, from the outside, so that the card itself did not have to be changed: the form's hands clench, a
/// black hole grows on every enemy, and the card deals its damage as they burst. This stands in for one line
/// in the card (<c>await AxebotMoveCmd.BlackHoleStrike(Owner.Creature, CombatState.HittableEnemies.ToList());</c>
/// before the attack); once the card has it, delete this file.
/// </summary>
[HarmonyPatch(typeof(BlackHoleStrike), "OnPlay")]
public static class BlackHoleStrikeLink
{
    private static readonly MethodInfo? Play = AccessTools.Method(typeof(BlackHoleStrike), "OnPlay");

    // Set for the one call in which the card's own code is run from here, so that call is let through.
    private static bool _passing;

    public static bool Prefix(BlackHoleStrike __instance, PlayerChoiceContext choiceContext, CardPlay cardPlay, ref Task __result)
    {
        if (_passing || Play == null)
        {
            return true;
        }

        __result = WithTheShow(__instance, choiceContext, cardPlay);
        return false;
    }

    private static async Task WithTheShow(BlackHoleStrike card, PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        try
        {
            Creature owner = card.Owner.Creature;
            List<Creature> enemies = owner.CombatState?.HittableEnemies.ToList() ?? [];
            if (enemies.Count > 0)
            {
                await AxebotMoveCmd.BlackHoleStrike(owner, enemies);
            }
        }
        catch (Exception exception)
        {
            // The show is only a show: the card does what it does without it.
            MainFile.Logger.Warn($"블랙홀 타격's move could not be played: {exception.Message}");
        }

        await TheCardItself(card, choiceContext, cardPlay);
    }

    private static Task TheCardItself(BlackHoleStrike card, PlayerChoiceContext choiceContext, CardPlay cardPlay)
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
