using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using SuperAxebot.SuperAxebotCode.Cards.Rare;

namespace SuperAxebot.SuperAxebotCode.Moves;

/// <summary>
/// Plays <see cref="AxebotMoveCmd.GoldenHammerStrike"/> when 황금 망치 타격 (<see cref="GoldenHammerStrike"/>)
/// is played, from the outside, so that the card itself did not have to be changed: the golden hammer comes
/// down on its rockets, and the card deals its damage to everybody as it lands. This stands in for one line
/// in the card (<c>await AxebotMoveCmd.GoldenHammerStrike(Owner.Creature, CombatState.HittableEnemies.ToList());</c>
/// before the attack); once the card has it, delete this file.
/// </summary>
[HarmonyPatch(typeof(GoldenHammerStrike), "OnPlay")]
public static class GoldenHammerStrikeLink
{
    private static readonly MethodInfo? Play = AccessTools.Method(typeof(GoldenHammerStrike), "OnPlay");

    // Set for the one call in which the card's own code is run from here, so that call is let through.
    private static bool _passing;

    public static bool Prefix(GoldenHammerStrike __instance, PlayerChoiceContext choiceContext, CardPlay cardPlay, ref Task __result)
    {
        if (_passing || Play == null)
        {
            return true;
        }

        __result = WithTheShow(__instance, choiceContext, cardPlay);
        return false;
    }

    private static async Task WithTheShow(GoldenHammerStrike card, PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        try
        {
            // Only when the card itself will go on to hit somebody.
            Creature owner = card.Owner.Creature;
            if (owner.CombatState is { } fight && fight.HittableEnemies.Any())
            {
                await AxebotMoveCmd.GoldenHammerStrike(owner, fight.HittableEnemies.ToList());
            }
        }
        catch (Exception exception)
        {
            // The show is only a show: the card does what it does without it.
            MainFile.Logger.Warn($"황금 망치 타격's move could not be played: {exception.Message}");
        }

        await TheCardItself(card, choiceContext, cardPlay);
    }

    private static Task TheCardItself(GoldenHammerStrike card, PlayerChoiceContext choiceContext, CardPlay cardPlay)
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
