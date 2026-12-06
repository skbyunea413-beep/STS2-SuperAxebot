using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Moves;

/// <summary>
/// Starts <see cref="AxebotMoveCmd.SupernovaReflect"/> each time 초신성 수비's reflection
/// (<see cref="SupernovaReflectPower"/>) throws a blocked hit back, from the outside, so that the power
/// itself did not have to be changed. The conditions are the power's own, repeated here: if they change
/// there, change them here. The burst is only started: the damage goes back at once. This stands in for one
/// line beside the power's <c>Flash()</c> (<c>AxebotMoveCmd.SupernovaReflect(Owner);</c>); once the power has
/// it, delete this file.
/// </summary>
[HarmonyPatch(typeof(SupernovaReflectPower), nameof(SupernovaReflectPower.AfterDamageReceived))]
public static class SupernovaReflectLink
{
    public static void Prefix(SupernovaReflectPower __instance, Creature target, DamageResult result, ValueProp props,
        Creature? dealer)
    {
        try
        {
            if (target != __instance.Owner || !props.IsPoweredAttack() || result.BlockedDamage <= 0)
            {
                return;
            }

            if (dealer is { IsAlive: true } && dealer != __instance.Owner)
            {
                AxebotMoveCmd.SupernovaReflect(__instance.Owner);
            }
        }
        catch (Exception exception)
        {
            // The show is only a show: the power does what it does without it.
            MainFile.Logger.Warn($"초신성 수비's burst could not be played: {exception.Message}");
        }
    }
}
