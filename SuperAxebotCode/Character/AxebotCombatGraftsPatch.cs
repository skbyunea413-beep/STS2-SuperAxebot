using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using SuperAxebot.SuperAxebotCode.Parts;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Character;

/// <summary>
/// Applies each Axebot player's currently docked monster arm grafts to their combat visuals whenever a combat
/// <see cref="NCreature"/> is created or a part is swapped mid-run.
/// </summary>
[HarmonyPatch(typeof(NCreature), nameof(NCreature.Create))]
public static class AxebotCombatGraftsPatch
{
    private static void Postfix(Creature entity, NCreature? __result)
    {
        if (__result == null || entity.Player is not { Character: AxebotCharacter } player)
        {
            return;
        }

        Apply(__result.Visuals, player);
    }

    /// <summary>Updates the player's live combat visuals if currently in combat.</summary>
    public static void Refresh(Player player)
    {
        if (player.Character is not AxebotCharacter)
        {
            return;
        }

        try
        {
            NCreature? node = NCombatRoom.Instance?.GetCreatureNode(player.Creature);
            if (node != null)
            {
                Apply(node.Visuals, player);
            }
        }
        catch (Exception exception)
        {
            MainFile.Logger.Warn($"Could not refresh combat arm grafts: {exception.Message}");
        }
    }

    private static void Apply(NCreatureVisuals? visuals, Player player)
    {
        try
        {
            if (visuals == null)
            {
                return;
            }

            if ((visuals.GetNodeOrNull<Node2D>("Visuals") ?? visuals.GetNodeOrNull<Node2D>("%Visuals")) is not { } body)
            {
                return;
            }

            ArmGraftMount.Of(body)?.Wear(
                PartInstaller.Docked(player, PartSlot.Strike)?.Graft,
                PartInstaller.Docked(player, PartSlot.Defend)?.Graft);
        }
        catch (Exception exception)
        {
            MainFile.Logger.Warn($"Could not apply combat arm grafts: {exception.Message}");
        }
    }
}
