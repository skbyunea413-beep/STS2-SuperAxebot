using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Hooks;

namespace SuperAxebot.SuperAxebotCode.Companions;

/// <summary>
/// Vanilla enemy powers such as <c>PersonalHivePower</c> assume <c>Osty</c> is the only player pet and check
/// <c>dealer.Monster is Osty</c> before accessing <c>dealer.Player</c>. Redirecting <c>AxebotBuddy</c> to its
/// owner inside <see cref="Hook.AfterDamageReceived"/> (after damage calculation and Thorns) prevents those
/// powers from throwing a <see cref="NullReferenceException"/> and freezing the played card on screen.
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.AfterDamageReceived))]
internal static class BuddyDamageHookPatch
{
    [HarmonyPrefix]
    private static void RedirectBuddyDealer(Creature target, ref Creature? dealer)
    {
        if (target.Side == CombatSide.Enemy && dealer?.Monster is AxebotBuddy && dealer.PetOwner != null)
        {
            dealer = dealer.PetOwner.Creature;
        }
    }
}
