using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Cards.Ancient;
using SuperAxebot.SuperAxebotCode.Cards.Basic;
using SuperAxebot.SuperAxebotCode.Discs;
using SuperAxebot.SuperAxebotCode.Potions;
using SuperAxebot.SuperAxebotCode.Relics;

namespace SuperAxebot.SuperAxebotCode.Events;

/// <summary>
/// 불법 디스크 자판기 (Bootleg Disc Machine): Act 2–3 Axebot event.
/// Grants an unowned Boss Disc (triggering the full Weapon Get sequence!) for either HP + Clumsy or 140 Gold,
/// or safely upgrades Great Eruption / grants a Molten Oil potion.
/// </summary>
public sealed class BootlegDiscMachine : SuperAxebotEvent
{
    private const int GoldCost = 140;

    protected override string FallbackVanillaPortrait => "infested_automaton";

    public override ActModel[] Acts => [ModelDb.Act<Hive>(), ModelDb.Act<Glory>()];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new HpLossVar(16m),
        new GoldVar(GoldCost),
        new StringVar("DiscName")
    ];

    public override bool IsAllowed(IRunState runState)
    {
        if (!base.IsAllowed(runState))
        {
            return false;
        }

        return runState.Players.Any(p =>
            p.Relics.OfType<SuperheatedFurnace>().FirstOrDefault() is { } furnace
            && furnace.OwnedDiscs.Count < BossDiscCatalog.All.Count);
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        bool canAfford = Owner != null && Owner.Gold >= GoldCost;

        EventOption buyOption = canAfford
            ? new EventOption(this, BuyCrack, ModOptionKey("BUY_CRACK"))
            : LockedOption("BUY_CRACK_LOCKED");

        return
        [
            new EventOption(this, PirateDisc, ModOptionKey("PIRATE_DISC"),
                    HoverTipFactory.FromCard<Clumsy>())
                .ThatDoesDamage(DynamicVars.HpLoss.IntValue),
            buyOption,
            new EventOption(this, Unplug, ModOptionKey("UNPLUG"),
                HoverTipFactory.FromCard<GreatEruptionCard>())
        ];
    }

    private async Task PirateDisc()
    {
        if (Owner == null)
        {
            return;
        }

        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), Owner.Creature, DynamicVars.HpLoss.IntValue,
            ValueProp.Unblockable | ValueProp.Unpowered, null, null, null);
        CardModel curse = Owner.RunState.CreateCard<Clumsy>(Owner);
        CardCmd.PreviewCardPileAdd(await CardPileCmd.Add(curse, PileType.Deck), 1.5f, CardPreviewStyle.EventLayout);

        GrantRandomDisc();
        SetEventFinished(PageDescription("PIRATE_DISC"));
    }

    private async Task BuyCrack()
    {
        if (Owner == null)
        {
            return;
        }

        await PlayerCmd.LoseGold(GoldCost, Owner, GoldLossType.Spent);
        GrantRandomDisc();
        SetEventFinished(PageDescription("BUY_CRACK"));
    }

    private async Task Unplug()
    {
        if (Owner == null)
        {
            return;
        }

        CardModel? eruption = Owner.Deck.Cards
            .FirstOrDefault(c => c is (GreatEruptionCard or GrandEruptionCard) && c.IsUpgradable);
        if (eruption != null)
        {
            CardCmd.Upgrade(eruption);
            SetEventFinished(PageDescription("UNPLUG_UPGRADE"));
            return;
        }

        await PotionCmd.TryToProcure<MoltenOilPotion>(Owner);
        SetEventFinished(PageDescription("UNPLUG_POTION"));
    }

    private void GrantRandomDisc()
    {
        if (Owner?.Relics.OfType<SuperheatedFurnace>().FirstOrDefault() is not { } furnace)
        {
            return;
        }

        List<BossDiscId> remaining = BossDiscCatalog.All.Where(d => !furnace.HasDisc(d)).ToList();
        if (remaining.Count == 0)
        {
            return;
        }

        BossDiscId chosen = remaining[Rng.NextInt(remaining.Count)];
        ((StringVar)DynamicVars["DiscName"]).StringValue =
            LocString.GetIfExists("rest_site_ui", $"SUPERAXEBOT_WEAPON_GET.{chosen}.name")?.GetFormattedText()
            ?? chosen.ToString();
        furnace.Flash();
        furnace.AddDisc(chosen);
    }
}
