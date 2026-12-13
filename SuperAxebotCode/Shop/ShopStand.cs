using System.Reflection;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using SuperAxebot.SuperAxebotCode.Character;
using SuperAxebot.SuperAxebotCode.Parts;
using SuperAxebot.SuperAxebotCode.Shop.View;
using SuperAxebot.SuperAxebotCode.Workshop;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Shop;

/// <summary>
/// The Axebot's place at the merchant's. The game makes each player's figure there from a scene and expects a
/// Spine sprite in it to play "relaxed_loop" on; the Axebot's scene holds only a mark to know it by, and the
/// figure itself, <see cref="BrowsingAxebot"/>, is put into it here once the room knows whose figure is whose:
/// the game's own rig in the workshop's paint, head and arms, looking the wares over and scratching its head.
/// </summary>
public static class ShopStand
{
    /// <summary>The scene. <see cref="AxebotCharacter"/> names it as its merchant figure.</summary>
    public const string ScenePath = MainFile.ResPath + "/scenes/merchant_axebot.tscn";

    /// <summary>The child the Axebot's scene is known by.</summary>
    private const string Mark = "AxebotStand";

    private static readonly ConditionalWeakTable<NMerchantCharacter, BrowsingAxebot> Standing = new();
    private static readonly FieldInfo? Players = AccessTools.Field(typeof(NMerchantRoom), "_players");

    private static bool IsOurs(NMerchantCharacter figure) =>
        figure.GetNodeOrNull(Mark) != null
        || figure.FindChild(Mark, recursive: true, owned: false) != null;

    private static void Stand(NMerchantCharacter figure, Player player)
    {
        if (!IsOurs(figure) || Standing.TryGetValue(figure, out _))
        {
            return;
        }

        try
        {
            if (AxebotRig.Create() is not { } rig)
            {
                MainFile.Logger.Warn("The Axebot's rig could not be made for the merchant's.");
                return;
            }

            rig.SetPaint(PaintStore.Current);
            rig.PrepareHead();
            rig.SetHead(HeadStore.Card(HeadStore.Current));
            rig.SetSkin(SkinStore.Selected);
            Dress(rig, player);

            BrowsingAxebot browsing = new(rig, BrowsingAxebot.StandSize);
            figure.AddChild(browsing.Root);
            Standing.Add(figure, browsing);
        }
        catch (Exception exception)
        {
            // An empty spot is better than a shop that will not open.
            MainFile.Logger.Error($"The Axebot could not come into the merchant's: {exception}");
        }
    }

    /// <summary>The arms docked in the workshop.</summary>
    private static void Dress(AxebotRig rig, Player player)
    {
        try
        {
            foreach (PartSlot slot in Enum.GetValues<PartSlot>())
            {
                rig.SetGraft((int)slot, PartInstaller.Docked(player, slot)?.Graft);
            }
        }
        catch (Exception exception)
        {
            MainFile.Logger.Warn($"The Axebot shops with its own arms: {exception.Message}");
        }
    }

    /// <summary>
    /// Vanilla <see cref="NMerchantCharacter._Ready"/> wraps <c>GetChild(0)</c> in a <c>MegaSprite</c>, which throws
    /// <c>InvalidOperationException</c> because <c>merchant_axebot.tscn</c> carries only the <c>AxebotStand</c> marker
    /// node until <see cref="Stand"/> attaches <see cref="BrowsingAxebot"/>. Skip vanilla <c>_Ready</c> for our scene.
    /// </summary>
    [HarmonyPatch(typeof(NMerchantCharacter), nameof(NMerchantCharacter._Ready))]
    private static class WhenTheFigureEntersTheRoom
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(NMerchantCharacter __instance) => !IsOurs(__instance);
    }

    /// <summary>The game plays its animations on the figure's first child as a Spine sprite; the Axebot's
    /// scene has none, and what its figure does is its own. Only the fall at the end of a run is passed on.</summary>
    [HarmonyPatch(typeof(NMerchantCharacter), nameof(NMerchantCharacter.PlayAnimation))]
    private static class WhenTheFigureIsToldToPlay
    {
        private static bool Prefix(NMerchantCharacter __instance, string anim)
        {
            if (!IsOurs(__instance))
            {
                return true;
            }

            if (anim == "die" && Standing.TryGetValue(__instance, out BrowsingAxebot? browsing))
            {
                browsing.Fall();
            }

            return false;
        }
    }

    /// <summary>The room has made its figures, in the order of its players (the one at this machine first).</summary>
    [HarmonyPatch(typeof(NMerchantRoom), "AfterRoomIsLoaded")]
    private static class WhenTheRoomHasItsFigures
    {
        private static void Postfix(NMerchantRoom __instance)
        {
            try
            {
                if (Players?.GetValue(__instance) is not List<Player> players)
                {
                    MainFile.Logger.Warn("The merchant's players could not be read; the Axebot stays out.");
                    return;
                }

                IReadOnlyList<NMerchantCharacter> figures = __instance.PlayerVisuals;
                for (int i = 0; i < figures.Count && i < players.Count; i++)
                {
                    if (players[i].Character is AxebotCharacter)
                    {
                        Stand(figures[i], players[i]);
                    }
                }
            }
            catch (Exception exception)
            {
                MainFile.Logger.Error($"The Axebot could not come into the merchant's: {exception}");
            }
        }
    }
}
