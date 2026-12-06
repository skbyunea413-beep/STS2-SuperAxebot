using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using SuperAxebot.SuperAxebotCode.Cards.Rare;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Moves;

/// <summary>
/// Plays <see cref="AxebotMoveCmd.SacrificeCannon"/> when 동료 희생포 (<see cref="SacrificeCannon"/>) is
/// played, from the outside, so that the card itself did not have to be changed: the companion is loaded into
/// the furnace and fired through the enemies, and the card destroys it and deals its damage as it goes up.
/// This stands in for one line in the card
/// (<c>await AxebotMoveCmd.SacrificeCannon(Owner.Creature, buddy, CombatState.HittableEnemies.ToList());</c>
/// before the companion is killed); once the card has it, delete this file.
/// </summary>
[HarmonyPatch(typeof(SacrificeCannon), "OnPlay")]
public static class SacrificeCannonLink
{
    private static readonly MethodInfo? Play = AccessTools.Method(typeof(SacrificeCannon), "OnPlay");

    // Set for the one call in which the card's own code is run from here, so that call is let through.
    private static bool _passing;

    public static bool Prefix(SacrificeCannon __instance, PlayerChoiceContext choiceContext, CardPlay cardPlay, ref Task __result)
    {
        if (_passing || Play == null)
        {
            return true;
        }

        __result = WithTheShow(__instance, choiceContext, cardPlay);
        return false;
    }

    private static async Task WithTheShow(SacrificeCannon card, PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        try
        {
            // Only what the card itself goes on to do: with no companion it does nothing, and nor does this.
            Creature owner = card.Owner.Creature;
            if (owner.CombatState != null && StockCmd.GetAliveBuddy(card.Owner) is { } buddy)
            {
                await AxebotMoveCmd.SacrificeCannon(owner, buddy, owner.CombatState.HittableEnemies.ToList());
            }
        }
        catch (Exception exception)
        {
            // The show is only a show: the card does what it does without it.
            MainFile.Logger.Warn($"동료 희생포's move could not be played: {exception.Message}");
        }

        await TheCardItself(card, choiceContext, cardPlay);
    }

    private static Task TheCardItself(SacrificeCannon card, PlayerChoiceContext choiceContext, CardPlay cardPlay)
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
