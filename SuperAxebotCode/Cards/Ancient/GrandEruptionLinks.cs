using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Cards.Basic;
using SuperAxebot.SuperAxebotCode.Cards.Uncommon;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Cards.Ancient;

/// <summary>
/// What ties <see cref="GrandEruptionCard"/> (대 분 화!) into the game and into the rest of the mod, from
/// the outside, so that nothing else had to be changed for it.
/// </summary>
public static class GrandEruptionLinks
{
    /// <summary>
    /// Orobas's Archaic Tooth turns a character's starter card into its Ancient card, from a list of its own
    /// (Bash into Break and so on). 대분화 into 대 분 화! is added to that list each time the relic reads it,
    /// which also makes Orobas offer the relic to the Axebot at all, and keeps the Dusty Tome from handing the
    /// card out.
    /// </summary>
    [HarmonyPatch]
    public static class ToothKnowsTheAxebot
    {
        private static MethodBase? List => AccessTools.PropertyGetter(typeof(ArchaicTooth), "TranscendenceUpgrades");

        public static bool Prepare()
        {
            if (List != null)
            {
                return true;
            }

            MainFile.Logger.Warn("The Archaic Tooth has no list of cards to turn: 대분화 will not become 대 분 화!.");
            return false;
        }

        public static MethodBase TargetMethod() => List!;

        public static void Postfix(Dictionary<ModelId, CardModel> __result)
        {
            __result[ModelDb.Card<GreatEruptionCard>().Id] = ModelDb.Card<GrandEruptionCard>();
        }
    }

    // The three below stand in for a change in the mod's own code: FurnaceChargePower, OverloadEruptionPower and
    // EmergencyVent each ask "is this a GreatEruptionCard?", which 대 분 화! is not. Each stand-in does nothing
    // once the place it stands in for answers for 대 분 화! itself, and can then be deleted.

    /// <summary>용광로 충전 adds to 대 분 화! as it does to 대분화.</summary>
    [HarmonyPatch(typeof(FurnaceChargePower), nameof(FurnaceChargePower.ModifyDamageAdditive))]
    public static class ChargeCounts
    {
        public static void Postfix(FurnaceChargePower __instance, ref decimal __result, ValueProp props, Creature? dealer,
            CardModel? cardSource)
        {
            if (__result == 0m && dealer == __instance.Owner && cardSource is GrandEruptionCard && props.IsPoweredAttack())
            {
                __result = __instance.Amount;
            }
        }
    }

    /// <summary>과부하 doubles 대 분 화! as it does 대분화.</summary>
    [HarmonyPatch(typeof(OverloadEruptionPower), nameof(OverloadEruptionPower.ModifyDamageMultiplicative))]
    public static class OverloadCounts
    {
        public static void Postfix(OverloadEruptionPower __instance, ref decimal __result, ValueProp props, Creature? dealer,
            CardModel? cardSource)
        {
            if (__result == 1m && dealer == __instance.Owner && cardSource is GrandEruptionCard && props.IsPoweredAttack())
            {
                __result = 2m;
            }
        }
    }

    /// <summary>긴급 배출 fetches 대 분 화! to the hand as it does 대분화.</summary>
    [HarmonyPatch(typeof(EmergencyVent), "OnPlay")]
    public static class VentFetches
    {
        public static void Postfix(EmergencyVent __instance, ref Task __result)
        {
            __result = Fetch(__result, __instance);
        }

        private static async Task Fetch(Task played, EmergencyVent vent)
        {
            await played;
            List<GrandEruptionCard> more = (vent.Owner.PlayerCombatState?.AllCards ?? [])
                .OfType<GrandEruptionCard>()
                .Where(card => card.Pile is not { Type: PileType.Hand })
                .ToList();
            if (more.Count > 0)
            {
                await CardPileCmd.Add(more, PileType.Hand);
            }
        }
    }
}
