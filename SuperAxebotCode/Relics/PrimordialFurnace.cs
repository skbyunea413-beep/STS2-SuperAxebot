using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;

namespace SuperAxebot.SuperAxebotCode.Relics;

/// <summary>
/// 태초의 용광로 (Primordial Furnace): Orobas's Ancient upgrade of Superheated Furnace.
/// - Grants Vigor 3 at the start of EVERY turn (up from Vigor 2 at combat start).
/// - Preserves all owned arm parts, docked arms, and defeated Boss Discs.
/// - Both docked arm parts' effects also trigger on Great Eruption and Grand Eruption.
/// </summary>
public sealed class PrimordialFurnace : SuperheatedFurnace
{
    protected override int VigorAmount => 3;
    protected override bool VigorPerTurn => true;
    public override bool AppliesArmsToEruption => true;
}

/// <summary>Hooks Primordial Furnace into Touch of Orobas and transfers saved parts/discs on replacement.</summary>
public static class PrimordialFurnaceLinks
{
    [HarmonyPatch]
    public static class OrobasKnowsTheFurnace
    {
        private static MethodBase? List => AccessTools.PropertyGetter(typeof(TouchOfOrobas), "RefinementUpgrades");

        public static bool Prepare() => List != null;

        public static MethodBase TargetMethod() => List!;

        public static void Postfix(Dictionary<ModelId, RelicModel> __result)
        {
            __result[ModelDb.Relic<SuperheatedFurnace>().Id] = ModelDb.Relic<PrimordialFurnace>();
        }
    }

    [HarmonyPatch(typeof(RelicCmd), nameof(RelicCmd.Replace))]
    public static class TransferFurnaceState
    {
        [HarmonyPrefix]
        public static void Prefix(RelicModel original, RelicModel replace)
        {
            if (original is SuperheatedFurnace oldFurnace && replace is SuperheatedFurnace newFurnace)
            {
                newFurnace.CopyStateFrom(oldFurnace);
            }
        }
    }
}
