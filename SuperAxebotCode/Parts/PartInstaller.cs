using System.Reflection;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.ValueProps;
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

/// <summary>
/// Allows vanilla and other non-arm enchantments (e.g. Tezcatara's Ember from Nutritious Soup, Sharp, Nimble, Goopy)
/// to enchant Strike/Defend cards even while an <see cref="AxebotPart"/> is docked in the card's enchantment slot.
/// When a non-arm enchantment is applied, the visual arm enchantment steps aside cleanly so the card keeps the real
/// enchantment permanently, while <see cref="SuperheatedFurnace"/> continues applying the docked arm's effect in combat.
/// </summary>
internal static class ArmEnchantmentCoexistencePatches
{
    private static readonly MethodInfo? CardEnchantmentSetter =
        AccessTools.PropertySetter(typeof(CardModel), nameof(CardModel.Enchantment));

    [HarmonyPatch(typeof(EnchantmentModel), nameof(EnchantmentModel.CanEnchant))]
    private static class AllowVanillaEnchantOverArmPart
    {
        [HarmonyPrefix]
        private static void Prefix(EnchantmentModel __instance, CardModel? card, out EnchantmentModel? __state)
        {
            if (__instance is not AxebotPart && card?.Enchantment is AxebotPart part && CardEnchantmentSetter != null)
            {
                __state = part;
                CardEnchantmentSetter.Invoke(card, [null]);
            }
            else
            {
                __state = null;
            }
        }

        [HarmonyFinalizer]
        private static void Finalizer(CardModel? card, EnchantmentModel? __state)
        {
            if (card != null && __state != null)
            {
                CardEnchantmentSetter?.Invoke(card, [__state]);
            }
        }
    }

    [HarmonyPatch(typeof(CardCmd), nameof(CardCmd.Enchant), typeof(EnchantmentModel), typeof(CardModel), typeof(decimal))]
    private static class DetachArmPartBeforeVanillaEnchant
    {
        [HarmonyPrefix]
        private static void Prefix(EnchantmentModel? enchantment, CardModel? card)
        {
            if (enchantment is not null and not AxebotPart && card?.Enchantment is AxebotPart oldPart)
            {
                oldPart.OnDetach();
                CardCmd.ClearEnchantment(card);
            }
        }
    }

    private static List<AxebotPart> GetUnattachedDockedArms(CardModel card, out SuperheatedFurnace? furnace)
    {
        furnace = null;
        if (!card.IsMutable || card.Owner is not { } owner)
        {
            return [];
        }

        furnace = owner.Relics.OfType<SuperheatedFurnace>().FirstOrDefault();
        if (furnace == null)
        {
            return [];
        }

        bool eruptionArms = furnace.AppliesArmsToEruption && SuperheatedFurnace.IsEruptionCard(card);
        bool isStrike = card.Tags.Contains(CardTag.Strike) || eruptionArms;
        bool isDefend = card.Tags.Contains(CardTag.Defend) || eruptionArms;
        if (!isStrike && !isDefend)
        {
            return [];
        }

        List<AxebotPart> extra = [];
        if (isStrike && PartInstaller.Docked(owner, PartSlot.Strike) is { } strikeArm
            && card.Enchantment?.Id != strikeArm.Id)
        {
            extra.Add(strikeArm);
        }

        if (isDefend && PartInstaller.Docked(owner, PartSlot.Defend) is { } defendArm
            && card.Enchantment?.Id != defendArm.Id)
        {
            extra.Add(defendArm);
        }

        return extra;
    }

    [HarmonyPatch(typeof(CardModel), nameof(CardModel.HoverTips), MethodType.Getter)]
    private static class ShowDockedArmHoverTips
    {
        [HarmonyPostfix]
        private static void Postfix(CardModel __instance, ref IEnumerable<IHoverTip> __result)
        {
            List<AxebotPart> extra = GetUnattachedDockedArms(__instance, out _);
            if (extra.Count == 0)
            {
                return;
            }

            List<IHoverTip> merged = __result.ToList();
            foreach (AxebotPart arm in extra)
            {
                merged.AddRange(arm.HoverTips);
            }

            __result = merged;
        }
    }

    [HarmonyPatch]
    private static class ShowDockedArmExtraCardText
    {
        private static MethodBase? Target => typeof(CardModel)
            .GetMethods(BindingFlags.NonPublic | BindingFlags.Instance)
            .FirstOrDefault(m => m.Name == "GetDescriptionForPile" && m.GetParameters().Length == 3);

        private static bool Prepare() => Target != null;

        private static MethodBase TargetMethod() => Target!;

        [HarmonyPostfix]
        private static void Postfix(CardModel __instance, ref string __result)
        {
            List<AxebotPart> extra = GetUnattachedDockedArms(__instance, out SuperheatedFurnace? furnace);
            if (extra.Count == 0)
            {
                return;
            }

            foreach (AxebotPart arm in extra)
            {
                if (furnace != null && furnace.IsUnattachedOnceSpent(__instance, arm))
                {
                    continue;
                }

                if (arm.DynamicExtraCardText is { } loc)
                {
                    string line = "[purple]" + loc.GetFormattedText() + "[/purple]";
                    __result = string.IsNullOrEmpty(__result) ? line : __result + "\n" + line;
                }
            }
        }
    }

    [HarmonyPatch(typeof(DamageVar), nameof(DamageVar.UpdateCardPreview))]
    private static class PreviewUnattachedDockedArmDamage
    {
        [HarmonyPostfix]
        private static void Postfix(DamageVar __instance, CardModel card, bool runGlobalHooks)
        {
            List<AxebotPart> extra = GetUnattachedDockedArms(card, out SuperheatedFurnace? furnace);
            if (extra.Count == 0)
            {
                return;
            }

            decimal bonus = 0m;
            foreach (AxebotPart arm in extra)
            {
                if (arm.Slot == PartSlot.Strike && (furnace == null || !furnace.IsUnattachedOnceSpent(card, arm)))
                {
                    bonus += arm.EnchantDamageAdditive(__instance.EnchantedValue, __instance.Props);
                }
            }

            if (bonus == 0m)
            {
                return;
            }

            if (!runGlobalHooks)
            {
                __instance.PreviewValue += bonus;
            }

            if (!card.IsEnchantmentPreview)
            {
                __instance.EnchantedValue += bonus;
            }
        }
    }

    [HarmonyPatch(typeof(BlockVar), nameof(BlockVar.UpdateCardPreview))]
    private static class PreviewUnattachedDockedArmBlock
    {
        [HarmonyPostfix]
        private static void Postfix(BlockVar __instance, CardModel card, bool runGlobalHooks)
        {
            if (!__instance.Props.IsPoweredCardOrMonsterMoveBlock())
            {
                return;
            }

            List<AxebotPart> extra = GetUnattachedDockedArms(card, out _);
            if (extra.Count == 0)
            {
                return;
            }

            decimal bonus = 0m;
            foreach (AxebotPart arm in extra)
            {
                if (arm.Slot == PartSlot.Defend)
                {
                    bonus += arm.EnchantBlockAdditive(__instance.EnchantedValue);
                }
            }

            if (bonus == 0m)
            {
                return;
            }

            if (!runGlobalHooks)
            {
                __instance.PreviewValue += bonus;
            }

            if (!card.IsEnchantmentPreview)
            {
                __instance.EnchantedValue += bonus;
            }
        }
    }

    private static readonly ConditionalWeakTable<NCard, List<Control>> ExtraTabs = new();

    private static void HideExtraTabs(NCard card)
    {
        if (!ExtraTabs.TryGetValue(card, out List<Control>? tabs))
        {
            return;
        }

        foreach (Control tab in tabs)
        {
            if (GodotObject.IsInstanceValid(tab))
            {
                tab.Visible = false;
            }
        }
    }

    private static Control? CreateExtraTab(Control baseTab, int index)
    {
        Node? parent = baseTab.GetParent();
        if (parent == null)
        {
            return null;
        }

        if (baseTab.Duplicate(0) is not Control clone)
        {
            return null;
        }

        clone.UniqueNameInOwner = false;
        clone.Name = $"SuperAxebotExtraEnchant_{index}";
        clone.MouseFilter = Control.MouseFilterEnum.Ignore;
        if (clone.Material is Material mat)
        {
            clone.Material = (Material)mat.Duplicate();
        }

        parent.AddChild(clone);
        // Place right beside the vanilla enchantment tab so z-order matches.
        int baseIndex = baseTab.GetIndex();
        parent.MoveChild(clone, Math.Min(baseIndex + 1 + index, parent.GetChildCount() - 1));
        return clone;
    }

    [HarmonyPatch(typeof(NCard), "UpdateEnchantmentVisuals")]
    private static class StackExtraEnchantmentTabs
    {
        [HarmonyPostfix]
        private static void Postfix(NCard __instance)
        {
            try
            {
                CardModel? model = __instance.Model;
                Control? baseTab = __instance.EnchantmentTab;
                if (model == null || baseTab == null || !GodotObject.IsInstanceValid(baseTab))
                {
                    HideExtraTabs(__instance);
                    return;
                }

                List<AxebotPart> extra = GetUnattachedDockedArms(model, out SuperheatedFurnace? furnace);
                if (extra.Count == 0)
                {
                    HideExtraTabs(__instance);
                    return;
                }

                List<Control> tabs = ExtraTabs.GetOrCreateValue(__instance);
                tabs.RemoveAll(t => !GodotObject.IsInstanceValid(t));

                while (tabs.Count < extra.Count)
                {
                    Control? created = CreateExtraTab(baseTab, tabs.Count);
                    if (created == null)
                    {
                        break;
                    }

                    tabs.Add(created);
                }

                float tabHeight = baseTab.Size.Y * MathF.Abs(baseTab.Scale.Y);
                float stepY = MathF.Max(tabHeight > 1f ? tabHeight + 2f : 46f, 44f);
                int startSlot = baseTab.Visible ? 1 : 0;

                for (int i = 0; i < tabs.Count; i++)
                {
                    Control tab = tabs[i];
                    if (i >= extra.Count)
                    {
                        tab.Visible = false;
                        continue;
                    }

                    AxebotPart arm = extra[i];
                    tab.Visible = true;
                    tab.Position = baseTab.Position + Vector2.Down * (stepY * (startSlot + i));

                    if (tab.GetNodeOrNull<TextureRect>("Icon") is { } icon)
                    {
                        icon.Texture = arm.Icon;
                        bool spent = furnace != null && furnace.IsUnattachedOnceSpent(model, arm);
                        icon.UseParentMaterial = spent;
                        tab.Modulate = spent ? new Color(1f, 1f, 1f, 0.9f) : Colors.White;
                        if (tab.Material is ShaderMaterial shader)
                        {
                            shader.SetShaderParameter("s", spent ? 0.1f : 0.4f);
                        }
                    }

                    if (tab.GetNodeOrNull<Control>("Label") is { } label)
                    {
                        label.Visible = false;
                    }
                }
            }
            catch (Exception exception)
            {
                MainFile.Logger.Warn($"Could not stack extra enchantment tabs on card: {exception.Message}");
            }
        }
    }

    [HarmonyPatch(typeof(NCard), nameof(NCard.OnFreedToPool))]
    private static class ClearExtraTabsOnFree
    {
        [HarmonyPostfix]
        private static void Postfix(NCard __instance) => HideExtraTabs(__instance);
    }

    [HarmonyPatch(typeof(NCard), nameof(NCard.OnReturnedFromPool))]
    private static class ClearExtraTabsOnReturn
    {
        [HarmonyPostfix]
        private static void Postfix(NCard __instance) => HideExtraTabs(__instance);
    }
}
