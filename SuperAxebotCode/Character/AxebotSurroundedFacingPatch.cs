using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace SuperAxebot.SuperAxebotCode.Character;

/// <summary>
/// Prevents <see cref="NCreatureVisuals.RemoveFormVfx"/> from throwing when a creature built from a monster scene
/// has no <c>%FormVfx</c> holder node during death animation cleanup.
/// </summary>
[HarmonyPatch(typeof(NCreatureVisuals), nameof(NCreatureVisuals.RemoveFormVfx))]
public static class AxebotRemoveFormVfxSafetyPatch
{
    [HarmonyPrefix]
    public static bool Prefix(NCreatureVisuals __instance) => __instance.FormVfxHolder != null;
}

/// <summary>
/// Fixes <see cref="SurroundedPower"/> facing direction for Axebot (and its Reserve Axebot companion).
/// Because Axebot reuses the vanilla monster Spine rig mirrored horizontally (<see cref="AxebotCharacter.FaceRight"/>),
/// its <c>Body.Scale.X</c> is negative when facing Right and positive when facing Left — the exact opposite of
/// standard player rigs that <see cref="SurroundedPower"/> assumes.
/// </summary>
[HarmonyPatch(typeof(SurroundedPower), "FlipScale", [typeof(Node2D)])]
public static class AxebotSurroundedFacingPatch
{
    [HarmonyPrefix]
    public static bool Prefix(SurroundedPower __instance, Node2D? body, ref Task __result)
    {
        if (__instance.Owner?.Player?.Character is not AxebotCharacter)
        {
            return true;
        }

        if (body != null)
        {
            float x = body.Scale.X;
            bool shouldFlip = (__instance.Facing == SurroundedPower.Direction.Right && x > 0f)
                || (__instance.Facing == SurroundedPower.Direction.Left && x < 0f);
            if (shouldFlip)
            {
                body.Scale *= new Vector2(-1f, 1f);
            }
        }

        __result = Task.CompletedTask;
        return false;
    }
}
