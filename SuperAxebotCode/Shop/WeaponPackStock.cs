using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using SuperAxebot.SuperAxebotCode.Cards.Token;
using SuperAxebot.SuperAxebotCode.Character;
using SuperAxebot.SuperAxebotCode.Parts;
using SuperAxebot.SuperAxebotCode.Relics;

namespace SuperAxebot.SuperAxebotCode.Shop;

/// <summary>
/// What the merchant sells the Axebot where the first of its two colorless cards would be: a weapon card pack
/// (<see cref="WeaponPack"/>) at a fixed price; the second colorless card stays. Everything else about the slot
/// is the game's own: its place on the rug, its price tag, discounts (the price goes through the game's price
/// hook as any does), the purchase and its sync between players. A pack is bought as a card; what happens
/// when it reaches the deck is the furnace's business.
/// <para>The pack is only stocked while there is an arm left to come out of it; with none left the merchant
/// sells its two colorless cards.</para>
/// <para>Only in a run of one player (the user, 2026-12-07: "멀티에서는 이게 일어나지 않게"): with company the
/// merchant is the game's own and sells its colorless cards.</para>
/// </summary>
public static class WeaponPackStock
{
    /// <summary>What a pack costs before discounts.</summary>
    public const int Price = 100;

    /// <summary>Which of the rug's two colorless slots the pack is in: the first. The other keeps the
    /// game's colorless card (the user, 2026-12-07: "카드팩 하나, 무색 카드 하나").</summary>
    private const int PackSlot = 0;

    /// <summary>The entries that sell packs, and the inventory each belongs to.</summary>
    private static readonly ConditionalWeakTable<MerchantCardEntry, MerchantInventory> Packs = new();

    private static readonly FieldInfo? ColorlessEntries = AccessTools.Field(typeof(MerchantInventory), "_colorlessCardEntries");
    private static readonly FieldInfo? Cost = AccessTools.Field(typeof(MerchantEntry), "_cost");
    private static readonly MethodInfo? SetResult = AccessTools.PropertySetter(typeof(MerchantCardEntry), nameof(MerchantCardEntry.CreationResult));

    /// <summary>True where the Axebot has the merchant to itself: its own run, nobody else in it.</summary>
    public static bool IsAxebotsShop(Player? player) =>
        player is { Character: AxebotCharacter } && player.RunState.Players.Count == 1;

    private static SuperheatedFurnace? Furnace(Player player) => player.Relics.OfType<SuperheatedFurnace>().FirstOrDefault();

    /// <summary>How many arms the player has yet to find.</summary>
    public static int ArmsLeft(Player player)
    {
        if (Furnace(player) is not { } furnace)
        {
            return 0;
        }

        HashSet<ModelId> owned = [.. furnace.OwnedParts.Select(part => part.Id)];
        return PartInstaller.AllParts.Count(part => !owned.Contains(part.Id));
    }

    /// <summary>Puts a pack in a slot if there is an arm left for it, and empties the slot if not.</summary>
    private static void Fill(MerchantCardEntry entry, MerchantInventory inventory)
    {
        Player player = inventory.Player;
        int others = inventory.ColorlessCardEntries.Count(other =>
            other != entry && other.CreationResult != null && Packs.TryGetValue(other, out _));
        if (ArmsLeft(player) > others)
        {
            CardModel pack = player.RunState.CreateCard(ModelDb.Card<WeaponPack>(), player);
            SetResult!.Invoke(entry, [new CardCreationResult(pack)]);
            Cost!.SetValue(entry, Price);
        }
        else
        {
            SetResult!.Invoke(entry, [null]);
        }
    }

    /// <summary>The game has put its two colorless cards on the rug: the first gives its place to a pack, the
    /// second stays. With no arm left to find, both stay. Patches <see cref="MerchantInventory.CreateForNormalMerchant"/>
    /// (present on both Stable 0.111.0 and Beta 0.114.0+) and reuses the existing slot entry in place so entry IDs
    /// and <c>PurchaseCompleted</c> subscriptions set up by <c>Setup()</c> remain intact.</summary>
    [HarmonyPatch(typeof(MerchantInventory), nameof(MerchantInventory.CreateForNormalMerchant))]
    private static class InPlaceOfOneColorlessCard
    {
        private static void Postfix(MerchantInventory __result)
        {
            Player player = __result.Player;
            if (!IsAxebotsShop(player) || ArmsLeft(player) == 0
                || Cost == null || SetResult == null
                || ColorlessEntries?.GetValue(__result) is not List<MerchantCardEntry> { Count: > PackSlot } entries)
            {
                return;
            }

            MerchantCardEntry entry = entries[PackSlot];
            CardCreationResult? previousResult = entry.CreationResult;
            object? previousCost = Cost.GetValue(entry);
            try
            {
                Packs.AddOrUpdate(entry, __result);
                Fill(entry, __result);
            }
            catch (Exception exception)
            {
                // The game's own colorless card is better than a shop that will not open.
                MainFile.Logger.Error($"The weapon pack could not be put on sale: {exception}");
                Packs.Remove(entry);
                SetResult.Invoke(entry, [previousResult]);
                Cost.SetValue(entry, previousCost);
            }
        }
    }

    /// <summary>The game fills a card slot from a pool of cards, when the shop is made and again when a relic
    /// restocks what was bought. A pack's slot is filled with another pack.</summary>
    [HarmonyPatch(typeof(MerchantCardEntry), nameof(MerchantCardEntry.Populate))]
    private static class WhenASlotIsFilled
    {
        private static bool Prefix(MerchantCardEntry __instance)
        {
            if (!Packs.TryGetValue(__instance, out MerchantInventory? inventory))
            {
                return true;
            }

            Fill(__instance, inventory);
            return false;
        }
    }

    /// <summary>A card's price goes by its rarity, a little up or down. A pack's is fixed.</summary>
    [HarmonyPatch(typeof(MerchantCardEntry), nameof(MerchantCardEntry.CalcCost))]
    private static class WhenASlotIsPriced
    {
        private static bool Prefix(MerchantCardEntry __instance)
        {
            if (!Packs.TryGetValue(__instance, out _))
            {
                return true;
            }

            Cost!.SetValue(__instance, Price);
            return false;
        }
    }

    /// <summary>After anything is bought every slot looks at itself again. A pack left on the rug when the
    /// last arm has just been found is taken off it.</summary>
    [HarmonyPatch(typeof(MerchantCardEntry), "UpdateEntry")]
    private static class WhenSomethingWasBought
    {
        private static bool Prefix(MerchantCardEntry __instance)
        {
            if (!Packs.TryGetValue(__instance, out MerchantInventory? inventory))
            {
                return true;
            }

            if (__instance.CreationResult != null && ArmsLeft(inventory.Player) == 0)
            {
                SetResult!.Invoke(__instance, [null]);
            }

            return false;
        }
    }
}
