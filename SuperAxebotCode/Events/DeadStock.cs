using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Odds;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Parts;
using SuperAxebot.SuperAxebotCode.Relics;

namespace SuperAxebot.SuperAxebotCode.Events;

/// <summary>
/// 악성재고 (Dead Stock): Guaranteed to appear on Axebot's very first '?' room in Act 1 on any map.
/// Welcomes the player to the Axebot Graveyard and grants the Salvaged Arm relic (+ 1 random arm part,
/// or + 2 arm parts for 8 HP).
/// </summary>
public sealed class DeadStock : SuperAxebotEvent
{
    protected override string FallbackVanillaPortrait => "trash_heap";

    public override ActModel[] Acts => [ModelDb.Act<Overgrowth>(), ModelDb.Act<Underdocks>()];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new HpLossVar(8m),
        new StringVar("PartName"),
        new StringVar("SecondPartName")
    ];

    public override bool IsAllowed(IRunState runState) =>
        base.IsAllowed(runState)
        && runState.CurrentActIndex == 0
        && !HasVisitedDeadStock(runState);

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        return
        [
            new EventOption(this, DigGrave, ModOptionKey("DIG_GRAVE"),
                HoverTipFactory.FromRelic<SalvagedArm>()),
            new EventOption(this, DigDeep, ModOptionKey("DIG_DEEP"),
                    HoverTipFactory.FromRelic<SalvagedArm>())
                .ThatDoesDamage(DynamicVars.HpLoss.IntValue)
        ];
    }

    private async Task DigGrave()
    {
        if (Owner == null)
        {
            return;
        }

        SuperheatedFurnace? furnace = Owner.Relics.OfType<SuperheatedFurnace>().FirstOrDefault();
        HashSet<ModelId> before = furnace != null ? [.. furnace.OwnedParts.Select(p => p.Id)] : [];

        await RelicCmd.Obtain<SalvagedArm>(Owner);

        if (furnace?.OwnedParts.FirstOrDefault(p => !before.Contains(p.Id)) is { } gained)
        {
            ((StringVar)DynamicVars["PartName"]).StringValue = gained.Title.GetFormattedText();
        }

        SetEventFinished(PageDescription("DIG_GRAVE"));
    }

    private async Task DigDeep()
    {
        if (Owner == null)
        {
            return;
        }

        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), Owner.Creature, DynamicVars.HpLoss.IntValue,
            ValueProp.Unblockable | ValueProp.Unpowered, null, null, null);

        SuperheatedFurnace? furnace = Owner.Relics.OfType<SuperheatedFurnace>().FirstOrDefault();
        HashSet<ModelId> before = furnace != null ? [.. furnace.OwnedParts.Select(p => p.Id)] : [];

        await RelicCmd.Obtain<SalvagedArm>(Owner);

        if (furnace?.OwnedParts.FirstOrDefault(p => !before.Contains(p.Id)) is { } first)
        {
            ((StringVar)DynamicVars["PartName"]).StringValue = first.Title.GetFormattedText();
        }

        if (furnace != null && SalvagedArm.GrantRandomPart(Owner, furnace) is { } extra)
        {
            ((StringVar)DynamicVars["SecondPartName"]).StringValue = extra.Title.GetFormattedText();
        }

        SetEventFinished(PageDescription("DIG_DEEP"));
    }

    internal static bool HasVisitedDeadStock(IRunState runState)
    {
        ModelId deadStockId = ModelDb.Event<DeadStock>().Id;
        if (runState is RunState concrete && concrete.VisitedEventIds.Contains(deadStockId))
        {
            return true;
        }

        return runState.Players.Any(p => p.Relics.OfType<SalvagedArm>().Any());
    }

    internal static bool ShouldForceNow(IRunState runState)
    {
        if (runState.Players.Count != 1 || runState.CurrentActIndex != 0 || !HasAxebotPlayer(runState))
        {
            return false;
        }

        return !HasVisitedDeadStock(runState);
    }
}

/// <summary>
/// Guarantees Act 1 '?' event pacing for Axebot:
/// 1) The very first '?' room in Act 1 is always <see cref="DeadStock"/>.
/// 2) Later in Act 1 (at a seed-chosen floor 5..8, or by the 3rd '?' event), <see cref="ScrapHeadDealer"/>
///    is also guaranteed once so players reliably encounter head unlocks early in a run.
/// </summary>
public static class DeadStockFirstUnknownPatches
{
    [HarmonyPatch(typeof(UnknownMapPointOdds), nameof(UnknownMapPointOdds.Roll))]
    public static class ForceFirstUnknownToEvent
    {
        [HarmonyPrefix]
        public static bool Prefix(IEnumerable<RoomType>? blacklist, IRunState? runState, ref RoomType __result)
        {
            try
            {
                if (runState != null
                    && (DeadStock.ShouldForceNow(runState) || ScrapHeadDealer.ShouldForceNow(runState))
                    && (blacklist == null || !blacklist.Contains(RoomType.Event)))
                {
                    __result = RoomType.Event;
                    return false;
                }
            }
            catch (Exception exception)
            {
                MainFile.Logger.Warn($"ForceFirstUnknownToEvent skipped due to error: {exception.Message}");
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(ActModel), nameof(ActModel.PullNextEvent))]
    public static class ForceFirstEventToDeadStock
    {
        [HarmonyPrefix]
        public static bool Prefix(RunState? runState, ref EventModel __result)
        {
            try
            {
                if (runState == null)
                {
                    return true;
                }

                if (DeadStock.ShouldForceNow(runState))
                {
                    EventModel deadStock = ModelDb.Event<DeadStock>();
                    runState.AddVisitedEvent(deadStock);
                    __result = deadStock;
                    return false;
                }

                if (ScrapHeadDealer.ShouldForceNow(runState))
                {
                    EventModel dealer = ModelDb.Event<ScrapHeadDealer>();
                    runState.AddVisitedEvent(dealer);
                    __result = dealer;
                    return false;
                }
            }
            catch (Exception exception)
            {
                MainFile.Logger.Warn($"ForceFirstEventToDeadStock skipped due to error: {exception.Message}");
            }

            return true;
        }
    }
}
