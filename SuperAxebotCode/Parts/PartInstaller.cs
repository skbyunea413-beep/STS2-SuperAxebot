using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using SuperAxebot.SuperAxebotCode.Cards.Parts;
using SuperAxebot.SuperAxebotCode.Character;
using SuperAxebot.SuperAxebotCode.Relics;

namespace SuperAxebot.SuperAxebotCode.Parts;

/// <summary>
/// Docks arms: puts a part on every Strike-tagged or Defend-tagged card in the deck, or takes it off again.
/// Docked arm IDs are persisted on SuperheatedFurnace so removing all Strikes or Defends never loses the arm.
/// Dual-tagged cards (both Strike and Defend, e.g. Strike=Defend) carry the Strike arm enchantment when docked
/// (falling back to the Defend arm), while SuperheatedFurnace applies the other docked arm's bonus automatically.
/// </summary>
public static class PartInstaller
{
    /// <summary>Every part in the mod (canonical models), in a fixed order.</summary>
    public static IReadOnlyList<AxebotPart> AllParts => PartCard.All.Select(card => card.Part).ToList();

    /// <summary>The part docked in an arm (canonical model), or null for the basic arm.</summary>
    public static AxebotPart? Docked(Player player, PartSlot slot)
    {
        if (player.Relics.OfType<SuperheatedFurnace>().FirstOrDefault() is { } furnace)
        {
            string saved = furnace.GetDockedPartId(slot);
            if (!string.IsNullOrEmpty(saved))
            {
                return AllParts.FirstOrDefault(part => part.Id.Entry == saved);
            }
        }

        ModelId? id = CardsOf(player, slot)
            .Select(card => card.Enchantment)
            .OfType<AxebotPart>()
            .FirstOrDefault(part => part.Slot == slot)?.Id;
        return id == null ? null : AllParts.FirstOrDefault(part => part.Id == id);
    }

    /// <summary>Docks a part in an arm; null puts the basic arm back.</summary>
    /// <param name="part">The canonical part model.</param>
    public static void Dock(Player player, PartSlot slot, AxebotPart? part)
    {
        if (player.Relics.OfType<SuperheatedFurnace>().FirstOrDefault() is { } furnace)
        {
            furnace.SetDockedPartId(slot, part?.Id.Entry ?? "");
        }

        foreach (CardModel card in CardsOf(player, slot))
        {
            if (IsDualTagged(card))
            {
                AxebotPart? primary = Docked(player, PartSlot.Strike) ?? Docked(player, PartSlot.Defend);
                ApplyToCard(card, primary);
            }
            else
            {
                ApplyToCard(card, part);
            }
        }

        AxebotCombatGraftsPatch.Refresh(player);
    }

    /// <summary>Applies the player's currently docked arm part to a newly acquired or generated card.</summary>
    public static void ApplyDockedPart(Player player, CardModel card)
    {
        if (IsDualTagged(card))
        {
            AxebotPart? primary = Docked(player, PartSlot.Strike) ?? Docked(player, PartSlot.Defend);
            if (primary != null && card.Enchantment == null)
            {
                CardCmd.Enchant(primary.ToMutable(), card, 1m);
            }

            return;
        }

        if (card.Tags.Contains(CardTag.Strike))
        {
            AxebotPart? strikePart = Docked(player, PartSlot.Strike);
            if (strikePart != null && card.Enchantment == null)
            {
                CardCmd.Enchant(strikePart.ToMutable(), card, 1m);
            }
        }
        else if (card.Tags.Contains(CardTag.Defend))
        {
            AxebotPart? defendPart = Docked(player, PartSlot.Defend);
            if (defendPart != null && card.Enchantment == null)
            {
                CardCmd.Enchant(defendPart.ToMutable(), card, 1m);
            }
        }
    }

    public static bool IsDualTagged(CardModel card) =>
        card.Tags.Contains(CardTag.Strike) && card.Tags.Contains(CardTag.Defend);

    private static void ApplyToCard(CardModel card, AxebotPart? part)
    {
        if (card.Enchantment is AxebotPart old)
        {
            if (old.Id == part?.Id)
            {
                return;
            }

            old.OnDetach();
            CardCmd.ClearEnchantment(card);
        }

        // A card that picked up some other enchantment along the way keeps it.
        if (part != null && card.Enchantment == null)
        {
            CardCmd.Enchant(part.ToMutable(), card, 1m);
        }
    }

    private static IEnumerable<CardModel> CardsOf(Player player, PartSlot slot)
    {
        return player.Deck.Cards.Where(card => slot == PartSlot.Strike
            ? card.Tags.Contains(CardTag.Strike)
            : card.Tags.Contains(CardTag.Defend));
    }
}
