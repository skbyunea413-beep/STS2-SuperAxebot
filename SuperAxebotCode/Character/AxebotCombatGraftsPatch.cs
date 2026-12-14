using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using SuperAxebot.SuperAxebotCode.Companions;
using SuperAxebot.SuperAxebotCode.Moves;
using SuperAxebot.SuperAxebotCode.Parts;
using SuperAxebot.SuperAxebotCode.Workshop;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Character;

/// <summary>
/// Bind at the creature level so combat and the run summary both use the actual owner.
/// Reserve units use their summoner's appearance without copying any grafts.
/// </summary>
[HarmonyPatch(typeof(Creature), nameof(Creature.CreateVisuals))]
public static class AxebotCombatGraftsPatch
{
    private static void Postfix(Creature __instance, NCreatureVisuals? __result)
    {
        if (__result is not { } visuals) return;
        bool buddy = __instance.Monster is AxebotBuddy;
        Player? player = buddy ? __instance.PetOwner : __instance.Player;
        if (player == null || (!buddy && player.Character is not AxebotCharacter)) return;
        if (!AppearanceSync.Active)
        {
            if (!buddy) Apply(visuals, player);
            return;
        }

        if ((visuals.GetNodeOrNull<Node2D>("Visuals") ?? visuals.GetNodeOrNull<Node2D>("%Visuals")) is not { } body)
            return;

        AxebotPainter? painter = PaintStore.Paint(body, AppearanceSync.For(player).Paint);
        try
        {
            HeadMount? head = HeadMount.Attach(body, painter?.HeadMaterial);
            ArmGraftMount? arms = buddy ? null : ArmGraftMount.Attach(body, painter);
            DollMount? costume = null;
            AppearanceSync.Bind(body, player, look =>
            {
                costume?.Remove();
                costume = null;
                if (painter != null && SkinStore.Art(look.Skin) is { } skin)
                {
                    arms?.Wear(null, null);
                    painter.Apply(new PaintJob());
                    head?.Wear(skin.Head, DollSkin.HeadLean);
                    costume = new DollMount(body, painter, skin);
                }
                else
                {
                    painter?.Apply(look.Paint);
                    head?.Wear(HeadStore.Card(look.Head));
                    if (!buddy) Apply(visuals, player);
                }
            });
        }
        catch (Exception exception)
        {
            MainFile.Logger.Warn($"Could not dress the Axebot in combat: {exception.Message}");
        }
        if (!buddy) AxebotMoveCmd.Attach(body, painter?.BodyMaterial);
    }

    /// <summary>Updates the player's live combat visuals if currently in combat.</summary>
    public static void Refresh(Player player)
    {
        // A costume covers the grafts. Docking still updates the player's cards and storage.
        if (player.Character is not AxebotCharacter || (AppearanceSync.Active && AppearanceSync.For(player).Skin != ""))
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
