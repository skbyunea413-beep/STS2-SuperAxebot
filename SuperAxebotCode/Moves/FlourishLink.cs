using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using SuperAxebot.SuperAxebotCode.Cards.Rare;
using SuperAxebot.SuperAxebotCode.Commands;
using SuperAxebot.SuperAxebotCode.Moves.View;

namespace SuperAxebot.SuperAxebotCode.Moves;

/// <summary>
/// The rare cards that have no move of their own, as they are played, from the outside, so that the cards
/// themselves did not have to be changed. Most of them get only the rig's own buff motion, the axe and the
/// hammer struck together twice (<see cref="AxebotMoveCmd.Buff"/>): not everything needs a show. Two get a
/// small thing of their own (<see cref="AxebotMoveCmd.Flourish"/>): 리미터 해제 lets off steam, red hot, and
/// for 동료 폭파 the companion goes up. Nothing waits for any of it. To change what a card gets, change
/// <see cref="Kinds"/>; a card that gets a real move leaves it.
///
/// Left with nothing on purpose (not everything needs a show): 철벽 돌격 (the companion's own blow), 타격=수비
/// and 최종 출력 (the game's own blow), 긴급 회수 and 연쇄 점화 (they open a card choice first), 위상 도약
/// (the barrier's own coming up).
/// </summary>
[HarmonyPatch]
public static class FlourishLink
{
    /// <summary>What each card gets: the plain buff motion where there is no kind.</summary>
    private static readonly Dictionary<Type, QuickFlourish.Kind?> Kinds = new()
    {
        [typeof(DoubleEruption)] = null,
        [typeof(SuperheatedCore)] = null,
        [typeof(OverdriveEngine)] = null,
        [typeof(EmergencyOutput)] = null,
        [typeof(Meltdown)] = null,
        [typeof(AssemblyLine)] = null,
        [typeof(InfiniteFactory)] = null,
        [typeof(FieldConverter)] = null,
        [typeof(IronFortress)] = null,
        [typeof(CombineProtocol)] = null,
        [typeof(DualResonance)] = null,
        [typeof(FullDeployment)] = null,
        [typeof(LimiterRelease)] = QuickFlourish.Kind.Vent,
        [typeof(BuddyDetonate)] = QuickFlourish.Kind.Blast
    };

    public static IEnumerable<MethodBase> TargetMethods() =>
        Kinds.Keys.Select(card => (MethodBase?)AccessTools.DeclaredMethod(card, "OnPlay")).OfType<MethodBase>();

    public static void Prefix(CardModel __instance)
    {
        try
        {
            if (!Kinds.TryGetValue(__instance.GetType(), out QuickFlourish.Kind? kind) || __instance.Owner is not { } owner)
            {
                return;
            }

            switch (kind)
            {
                case null:
                    AxebotMoveCmd.Buff(owner.Creature);
                    break;
                case QuickFlourish.Kind.Blast:
                    // Only if there is a companion to go up (without one the card does nothing).
                    if (StockCmd.GetAliveBuddy(owner) is { } buddy)
                    {
                        AxebotMoveCmd.Flourish(owner.Creature, QuickFlourish.Kind.Blast, buddy);
                    }

                    break;
                default:
                    AxebotMoveCmd.Flourish(owner.Creature, kind.Value);
                    break;
            }
        }
        catch (Exception exception)
        {
            // It is only for show: the card does what it does without it.
            MainFile.Logger.Warn($"A card's flourish could not be played: {exception.Message}");
        }
    }
}
