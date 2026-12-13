using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Workshop;

namespace SuperAxebot.SuperAxebotCode.Events;

/// <summary>
/// 수상한 고물상 (Scrap Head Dealer): Spawns in any Act for Axebot.
/// Offers two head cosmetics (prioritizing uncollected ones) to permanently unlock and immediately equip,
/// alongside run rewards (Max HP or Card Upgrade), or heal by keeping the Anvil head.
/// </summary>
public sealed class ScrapHeadDealer : SuperAxebotEvent
{
    private const int DefaultGoldCost = 45;
    private string _headA = "duck";
    private string _headB = "hero";

    protected override string FallbackVanillaPortrait => "trash_heap";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new StringVar("HeadA"),
        new StringVar("HeadB"),
        new HpLossVar(6m),
        new IntVar("MaxHp", 5m),
        new GoldVar(DefaultGoldCost),
        new HealVar(10m)
    ];

    public override bool IsAllowed(IRunState runState) =>
        base.IsAllowed(runState) && !HasVisitedScrapHeadDealer(runState);

    internal static bool HasVisitedScrapHeadDealer(IRunState runState)
    {
        ModelId id = ModelDb.Event<ScrapHeadDealer>().Id;
        if (runState is RunState concrete && concrete.VisitedEventIds.Contains(id))
        {
            return true;
        }

        return runState.MapPointHistory.Any(act =>
            act.Any(entry => entry.Rooms.Any(room => room.ModelId == id)));
    }

    public override void CalculateVars()
    {
        int affordable = Owner != null ? Math.Min(DefaultGoldCost, Owner.Gold) : DefaultGoldCost;
        DynamicVars.Gold.BaseValue = affordable;
        // Only the owner sees these names. HP, price and upgrades still resolve on every peer.
        if (Owner != null && !AxebotParty.IsLocal(Owner)) return;

        List<string> locked = HeadStore.DealerLockedIds.ToList();
        List<string> pool = [];

        while (pool.Count < 2 && locked.Count > 0)
        {
            int idx = Rng != null ? Rng.NextInt(locked.Count) : 0;
            pool.Add(locked[idx]);
            locked.RemoveAt(idx);
        }

        List<string> fallback = HeadStore.Ids.Where(id => !pool.Contains(id) && !HeadStore.EventOnly.Contains(id)).ToList();
        while (pool.Count < 2 && fallback.Count > 0)
        {
            int idx = Rng != null ? Rng.NextInt(fallback.Count) : 0;
            pool.Add(fallback[idx]);
            fallback.RemoveAt(idx);
        }

        _headA = pool.ElementAtOrDefault(0) ?? "duck";
        _headB = pool.ElementAtOrDefault(1) ?? "hero";

        ((StringVar)DynamicVars["HeadA"]).StringValue = HeadStore.DisplayName(_headA);
        ((StringVar)DynamicVars["HeadB"]).StringValue = HeadStore.DisplayName(_headB);
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        return
        [
            new EventOption(this, TakeHeadA, ModOptionKey("TAKE_HEAD_A"))
                .ThatDoesDamage(DynamicVars.HpLoss.IntValue),
            new EventOption(this, TakeHeadB, ModOptionKey("TAKE_HEAD_B")),
            new EventOption(this, KeepAnvil, ModOptionKey("KEEP_ANVIL"))
        ];
    }

    private async Task TakeHeadA()
    {
        if (Owner == null)
        {
            return;
        }

        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), Owner.Creature, DynamicVars.HpLoss.IntValue,
            ValueProp.Unblockable | ValueProp.Unpowered, null, null, null);
        if (AxebotParty.IsLocal(Owner)) HeadStore.Save(_headA);
        await CreatureCmd.GainMaxHp(Owner.Creature, DynamicVars["MaxHp"].BaseValue);
        SetEventFinished(PageDescription("TAKE_HEAD_A"));
    }

    private async Task TakeHeadB()
    {
        if (Owner == null)
        {
            return;
        }

        if (DynamicVars.Gold.IntValue > 0)
        {
            await PlayerCmd.LoseGold(DynamicVars.Gold.IntValue, Owner, GoldLossType.Spent);
        }

        if (AxebotParty.IsLocal(Owner)) HeadStore.Save(_headB);
        IEnumerable<CardModel> chosen = await CardSelectCmd.FromDeckForUpgrade(Owner,
            new CardSelectorPrefs(CardSelectorPrefs.UpgradeSelectionPrompt, 1));
        foreach (CardModel card in chosen)
        {
            CardCmd.Upgrade(card);
        }

        SetEventFinished(PageDescription("TAKE_HEAD_B"));
    }

    private async Task KeepAnvil()
    {
        if (Owner == null)
        {
            return;
        }

        await CreatureCmd.Heal(Owner.Creature, DynamicVars.Heal.BaseValue);
        SetEventFinished(PageDescription("KEEP_ANVIL"));
    }
}
