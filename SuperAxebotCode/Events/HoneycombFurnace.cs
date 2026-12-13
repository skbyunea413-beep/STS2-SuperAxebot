using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Relics;
using SuperAxebot.SuperAxebotCode.Workshop;

namespace SuperAxebot.SuperAxebotCode.Events;

/// <summary>
/// 벌집이 된 용광로 (Honeycomb Furnace): the Hive's own Axebot event (Act 2 only). A mass-produced Axebot
/// sits buried in wax, its furnace full of honey. Drink the honey (heal a quarter of Max HP), haul the whole
/// unit away (lose 10 HP, the Honeypot relic), or take only its head (50 Gold and the Hive head, which no
/// other event gives; 75 Gold once that head is owned).
/// </summary>
public sealed class HoneycombFurnace : SuperAxebotEvent
{
    public const string HeadId = "hive";

    private const decimal HealShare = 0.25m;
    private const int HeadGold = 50;
    private const int WaxGold = 75;

    protected override string FallbackVanillaPortrait => "infested_automaton";

    public override ActModel[] Acts => [ModelDb.Act<Hive>()];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new HealVar(0m),
        new HpLossVar(10m),
        new GoldVar(HeadGold),
        new IntVar("WaxGold", WaxGold)
    ];

    public override bool IsAllowed(IRunState runState) =>
        base.IsAllowed(runState) && !runState.Players.Any(p => p.Relics.OfType<Honeypot>().Any());

    public override void CalculateVars()
    {
        if (Owner != null)
        {
            DynamicVars.Heal.BaseValue = Math.Ceiling(Owner.Creature.MaxHp * HealShare);
        }
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        List<EventOption> options =
        [
            new EventOption(this, DrinkHoney, ModOptionKey("DRINK_HONEY")),
            new EventOption(this, HaulAway, ModOptionKey("HAUL_AWAY"),
                    HoverTipFactory.FromRelic<Honeypot>())
                .ThatDoesDamage(DynamicVars.HpLoss.IntValue)
        ];

        // Vanilla transmits the option index. Give each payout its own index in co-op so a
        // remote player's 75 Gold can never turn into 50 Gold on a different profile.
        bool local = Owner == null || AxebotParty.IsLocal(Owner);
        bool hasHead = local && HeadStore.IsUnlocked(HeadId);
        bool multiplayer = Owner != null && Owner.RunState.Players.Count > 1;
        if (multiplayer || !hasHead)
            options.Add(new EventOption(this, hasHead ? null : TakeHead, ModOptionKey("TAKE_HEAD")));
        if (multiplayer || hasHead)
            options.Add(new EventOption(this, local && !hasHead ? null : ScrapeWax, ModOptionKey("SCRAPE_WAX")));
        return options;
    }

    private async Task DrinkHoney()
    {
        if (Owner == null)
        {
            return;
        }

        await CreatureCmd.Heal(Owner.Creature, DynamicVars.Heal.BaseValue);
        SetEventFinished(PageDescription("DRINK_HONEY"));
    }

    private async Task HaulAway()
    {
        if (Owner == null)
        {
            return;
        }

        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), Owner.Creature, DynamicVars.HpLoss.IntValue,
            ValueProp.Unblockable | ValueProp.Unpowered, null, null, null);
        await RelicCmd.Obtain<Honeypot>(Owner);
        SetEventFinished(PageDescription("HAUL_AWAY"));
    }

    private async Task TakeHead()
    {
        if (Owner == null)
        {
            return;
        }

        if (AxebotParty.IsLocal(Owner)) HeadStore.Save(HeadId);
        await PlayerCmd.GainGold(DynamicVars.Gold.BaseValue, Owner);
        SetEventFinished(PageDescription("TAKE_HEAD"));
    }

    private async Task ScrapeWax()
    {
        if (Owner == null)
        {
            return;
        }

        await PlayerCmd.GainGold(DynamicVars["WaxGold"].BaseValue, Owner);
        SetEventFinished(PageDescription("SCRAPE_WAX"));
    }
}
