using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using SuperAxebot.SuperAxebotCode.Cards.Token;

namespace SuperAxebot.SuperAxebotCode.Moves;

/// <summary>
/// Gives 감마선 대분화 (<see cref="GammaRayEruption"/>) its own show from the outside, so that the card itself
/// did not have to be changed. The card asks for the ordinary 대분화 before each of its blows
/// (<c>await AxebotMoveCmd.GreatEruptionAll(Owner.Creature, victims);</c>); for as long as the card is being
/// played this marks its owner, and <see cref="AxebotMoveCmd.GreatEruptionAll"/> plays
/// <see cref="AxebotMoveCmd.GammaRay"/> for a marked owner in place of the gush. Once the card calls
/// <c>AxebotMoveCmd.GammaRay</c> itself, delete this file and the check in <c>GreatEruptionAll</c>.
/// </summary>
[HarmonyPatch(typeof(GammaRayEruption), "OnPlay")]
public static class GammaRayLink
{
    private static readonly MethodInfo? Play = AccessTools.Method(typeof(GammaRayEruption), "OnPlay");
    private static readonly List<Creature> Owners = [];

    // Set for the one call in which the card's own code is run from here, so that call is let through.
    private static bool _passing;

    /// <summary>True while this creature's 감마선 대분화 is being played.</summary>
    public static bool Playing(Creature owner) => Owners.Contains(owner);

    public static bool Prefix(GammaRayEruption __instance, PlayerChoiceContext choiceContext, CardPlay cardPlay, ref Task __result)
    {
        if (_passing || Play == null)
        {
            return true;
        }

        __result = Marked(__instance, choiceContext, cardPlay);
        return false;
    }

    private static async Task Marked(GammaRayEruption card, PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        Creature owner = card.Owner.Creature;
        Owners.Add(owner);
        try
        {
            await TheCardItself(card, choiceContext, cardPlay);
        }
        finally
        {
            Owners.Remove(owner);
        }
    }

    private static Task TheCardItself(GammaRayEruption card, PlayerChoiceContext choiceContext, CardPlay cardPlay)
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
