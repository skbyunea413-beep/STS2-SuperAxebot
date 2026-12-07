using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using SuperAxebot.SuperAxebotCode.Shop.View;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Shop;

/// <summary>
/// The Axebot's own merchant: another Axebot, sat in the merchant's place in the merchant's robe and hood
/// (<see cref="RobedAxebot"/>), which has nothing to say but a rattle. It keeps the shop that sells weapon card
/// packs (<see cref="WeaponPackStock"/>), and like the packs it is there only when an Axebot plays alone
/// (<see cref="WeaponPackStock.IsAxebotsShop"/>): with others in the run the shop is the game's own.
/// </summary>
public static class AxebotShopkeeper
{
    /// <summary>The lines it rattles, by what the game's merchant would be talking about: the keys are
    /// "SUPERAXEBOT_KEEPER.talk.&lt;kind&gt;.&lt;number&gt;" in the table of the merchant's own lines.</summary>
    private static readonly (string Kind, int Lines)[] Talk =
    [
        ("welcome", 2), ("openInventory", 3), ("foulPotion", 1), ("playerDead", 1), ("purchaseSuccess", 2),
        ("purchaseFailureGold", 2), ("purchaseFailureSpace", 1), ("purchaseFailureForbidden", 1)
    ];

    private const string MerchantVoice = "event:/sfx/npcs/merchant/";
    private const string Clank = "event:/sfx/enemy/enemy_attacks/axebot/axebot_buff";

    private static readonly FieldInfo? Players = AccessTools.Field(typeof(NMerchantRoom), "_players");
    private static readonly FieldInfo? Dialogue = AccessTools.Field(typeof(NMerchantRoom), "_dialogue");

    private static WeakReference<NMerchantRoom>? _room;
    private static WeakReference<RobedAxebot>? _keeper;

    /// <summary>The Axebot keeping the shop the player is in now, if it is one.</summary>
    private static RobedAxebot? Keeper =>
        _room != null && _room.TryGetTarget(out NMerchantRoom? room) && GodotObject.IsInstanceValid(room) && room.IsInsideTree()
        && _keeper != null && _keeper.TryGetTarget(out RobedAxebot? keeper)
            ? keeper
            : null;

    private static MerchantDialogueSet Rattles() => MerchantDialogueSet.CreateFromLocStrings(
        Talk.SelectMany(kind => Enumerable.Range(0, kind.Lines)
            .Select(line => new LocString("merchant_room", $"SUPERAXEBOT_KEEPER.talk.{kind.Kind}.{line}"))));

    /// <summary>The room is entering the tree, before <c>_Ready</c> hands its lines on to its button and wares.
    /// Patching <see cref="NMerchantRoom._Ready"/> works on both Stable 0.111.0 (where <c>NMerchantRoom.Create</c>
    /// exists) and Beta 0.114.0+ (where <c>NMerchantRoom</c> is abstract and <c>NStandardMerchantRoom.Create</c>
    /// initializes <c>_players</c> / <c>_dialogue</c> before calling <c>base._Ready()</c>).</summary>
    [HarmonyPatch(typeof(NMerchantRoom), nameof(NMerchantRoom._Ready))]
    private static class WhenTheRoomIsMade
    {
        private static void Prefix(NMerchantRoom __instance)
        {
            try
            {
                if (Players?.GetValue(__instance) is List<Player> { Count: 1 } players
                    && WeaponPackStock.IsAxebotsShop(players[0]))
                {
                    Dialogue?.SetValue(__instance, Rattles());
                }
            }
            catch (Exception exception)
            {
                MainFile.Logger.Warn($"The Axebot's merchant talks like the merchant: {exception.Message}");
            }
        }
    }

    /// <summary>The room is ready: the merchant sits in it.</summary>
    [HarmonyPatch(typeof(NMerchantRoom), "AfterRoomIsLoaded")]
    private static class WhenTheMerchantSits
    {
        private static void Postfix(NMerchantRoom __instance)
        {
            try
            {
                Node? button = __instance.MerchantButton ?? __instance.GetNodeOrNull<Node>("%MerchantButton");
                Node2D? merchant = button?.GetNodeOrNull<Node2D>("%MerchantVisual")
                    ?? __instance.FindChild("MerchantVisual", recursive: true, owned: false) as Node2D;
                if (Players?.GetValue(__instance) is not List<Player> { Count: 1 } players
                    || !WeaponPackStock.IsAxebotsShop(players[0])
                    || merchant == null
                    || merchant.Call("get_skeleton").AsGodotObject() == null)
                {
                    return;
                }

                if (AxebotRig.Create() is not { } behind || AxebotRig.Create() is not { } front)
                {
                    MainFile.Logger.Warn("The Axebot's rig could not be made for the merchant's seat.");
                    return;
                }

                _keeper = new WeakReference<RobedAxebot>(Keep(__instance, new RobedAxebot(merchant, behind, front)));
                _room = new WeakReference<NMerchantRoom>(__instance);
            }
            catch (Exception exception)
            {
                // The game's own merchant is better than a shop that will not open.
                MainFile.Logger.Error($"The Axebot could not take the merchant's seat: {exception}");
            }
        }

        /// <summary>Held by the room for as long as the room is there.</summary>
        private static RobedAxebot Keep(NMerchantRoom room, RobedAxebot keeper)
        {
            room.TreeExiting += () => GC.KeepAlive(keeper);
            return keeper;
        }
    }

    /// <summary>What the merchant would say aloud is a clank, and the Axebot shakes with it.</summary>
    [HarmonyPatch(typeof(SfxCmd), nameof(SfxCmd.Play), typeof(string), typeof(float))]
    private static class WhenTheMerchantSpeaks
    {
        private static void Prefix(ref string sfx, ref float volume)
        {
            if (sfx.StartsWith(MerchantVoice, StringComparison.Ordinal) && Keeper is { } keeper)
            {
                sfx = Clank;
                volume *= 0.7f;
                keeper.Rattle();
            }
        }
    }

    /// <summary>A line over its head: it rattles.</summary>
    [HarmonyPatch(typeof(NMerchantButton), nameof(NMerchantButton.PlayDialogue))]
    private static class WhenTheMerchantHasALine
    {
        private static void Postfix() => Keeper?.Rattle();
    }
}
