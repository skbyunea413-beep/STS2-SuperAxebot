using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Cards.Basic;
using SuperAxebot.SuperAxebotCode.Parts;
using SuperAxebot.SuperAxebotCode.Relics;

namespace SuperAxebot.SuperAxebotCode.Events;

/// <summary>
/// 양산형 폐기장 (Assembly Graveyard): Shared Act 1–3 Axebot event.
/// Salvage an unowned arm modification part for 8 HP, reboot an upgraded Reserve Deploy for 50 Gold, or collect 75 Gold.
/// </summary>
public sealed class AssemblyGraveyard : SuperAxebotEvent
{
    private const int RebootCost = 50;

    protected override string FallbackVanillaPortrait => "endless_conveyor";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new HpLossVar(8m),
        new IntVar("RebootGold", RebootCost),
        new GoldVar(75),
        new StringVar("PartName")
    ];

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        bool hasRemainingPart = GetRemainingParts().Count > 0;
        bool canAffordReboot = Owner != null && Owner.Gold >= RebootCost;

        EventOption salvageOption = hasRemainingPart
            ? new EventOption(this, SalvageArm, ModOptionKey("SALVAGE_ARM"))
                .ThatDoesDamage(DynamicVars.HpLoss.IntValue)
            : LockedOption("SALVAGE_ARM_LOCKED");

        EventOption rebootOption = canAffordReboot
            ? new EventOption(this, RebootReserve, ModOptionKey("REBOOT_RESERVE"),
                HoverTipFactory.FromCard<ReserveDeploy>(upgrade: true))
            : LockedOption("REBOOT_RESERVE_LOCKED");

        return
        [
            salvageOption,
            rebootOption,
            new EventOption(this, SellScrap, ModOptionKey("SELL_SCRAP"))
        ];
    }

    private List<AxebotPart> GetRemainingParts()
    {
        if (Owner?.Relics.OfType<SuperheatedFurnace>().FirstOrDefault() is not { } furnace)
        {
            return [];
        }

        HashSet<ModelId> owned = [.. furnace.OwnedParts.Select(p => p.Id)];
        return PartInstaller.AllParts.Where(p => !owned.Contains(p.Id)).ToList();
    }

    private async Task SalvageArm()
    {
        if (Owner?.Relics.OfType<SuperheatedFurnace>().FirstOrDefault() is not { } furnace)
        {
            return;
        }

        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), Owner.Creature, DynamicVars.HpLoss.IntValue,
            ValueProp.Unblockable | ValueProp.Unpowered, null, null, null);

        if (SalvagedArm.GrantRandomPart(Owner, furnace) is { } gained)
        {
            ((StringVar)DynamicVars["PartName"]).StringValue = gained.Title.GetFormattedText();
            furnace.Flash();
        }

        SetEventFinished(PageDescription("SALVAGE_ARM"));
    }

    private async Task RebootReserve()
    {
        if (Owner == null)
        {
            return;
        }

        await PlayerCmd.LoseGold(RebootCost, Owner, GoldLossType.Spent);
        CardModel card = Owner.RunState.CreateCard<ReserveDeploy>(Owner);
        CardCmd.Upgrade(card);
        CardCmd.PreviewCardPileAdd(await CardPileCmd.Add(card, PileType.Deck), 1.5f, CardPreviewStyle.EventLayout);
        SetEventFinished(PageDescription("REBOOT_RESERVE"));
    }

    private async Task SellScrap()
    {
        if (Owner == null)
        {
            return;
        }

        await PlayerCmd.GainGold(DynamicVars.Gold.BaseValue, Owner);
        SetEventFinished(PageDescription("SELL_SCRAP"));
    }
}
