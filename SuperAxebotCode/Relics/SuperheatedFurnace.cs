using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Cards.Ancient;
using SuperAxebot.SuperAxebotCode.Cards.Basic;
using SuperAxebot.SuperAxebotCode.Cards.Token;
using SuperAxebot.SuperAxebotCode.Commands;
using SuperAxebot.SuperAxebotCode.Discs;
using SuperAxebot.SuperAxebotCode.Parts;
using SuperAxebot.SuperAxebotCode.RestSite;

namespace SuperAxebot.SuperAxebotCode.Relics;

/// <summary>
/// 초고열 용광로 (Superheated Furnace): Axebot's starter relic.
/// - Enables Modify (개조) at Rest Sites and tracks owned arm parts.
/// - Automatically applies docked arm parts to newly acquired Strike/Defend cards.
/// - Defeating Act 1–2 Bosses grants their Boss Disc, empowering Great Eruption and adding combat passives.
/// </summary>
public class SuperheatedFurnace : SuperAxebotRelic
{
    private const char Separator = ',';
    private ICombatState? _dualTagOnceCombat;
    private readonly HashSet<(CardModel, ModelId)> _dualTagOnceUsed = [];
    private ICombatState? _crusherTurnCombat;
    private int _crusherTurnRound = -1;

    public override RelicRarity Rarity => RelicRarity.Starter;

    /// <summary>Vigor granted by the furnace (3 on Turn 1 for Superheated, 3 every turn for Primordial).</summary>
    protected virtual int VigorAmount => 3;

    /// <summary>When true (Primordial Furnace), Vigor triggers at the start of every player turn.</summary>
    protected virtual bool VigorPerTurn => false;

    /// <summary>When true (Primordial Furnace), docked arm parts also apply to Great Eruption / Grand Eruption.</summary>
    public virtual bool AppliesArmsToEruption => false;

    public static bool IsEruptionCard(CardModel? card) =>
        card is GreatEruptionCard or GrandEruptionCard or GammaRayEruption;

    /// <summary>Hover tip for Vigor.</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<VigorPower>()];

    public override bool ShowCounter => OwnedDiscs.Count > 0;
    public override int DisplayAmount => OwnedDiscs.Count;

    public void CopyStateFrom(SuperheatedFurnace other)
    {
        SuperAxebotOwnedParts = other.SuperAxebotOwnedParts;
        SuperAxebotBossDiscs = other.SuperAxebotBossDiscs;
        SuperAxebotDockedStrike = other.SuperAxebotDockedStrike;
        SuperAxebotDockedDefend = other.SuperAxebotDockedDefend;
        InvokeDisplayAmountChanged();
    }

    [SavedProperty]
    public string SuperAxebotOwnedParts { get; set; } = "";

    [SavedProperty]
    public string SuperAxebotBossDiscs { get; set; } = "";

    [SavedProperty]
    public string SuperAxebotDockedStrike { get; set; } = "";

    [SavedProperty]
    public string SuperAxebotDockedDefend { get; set; } = "";

    public string GetDockedPartId(PartSlot slot) =>
        slot == PartSlot.Strike ? SuperAxebotDockedStrike : SuperAxebotDockedDefend;

    public void SetDockedPartId(PartSlot slot, string id)
    {
        if (slot == PartSlot.Strike)
        {
            SuperAxebotDockedStrike = id;
        }
        else
        {
            SuperAxebotDockedDefend = id;
        }
    }

    public IReadOnlyList<AxebotPart> OwnedParts
    {
        get
        {
            HashSet<string> names = [.. SuperAxebotOwnedParts.Split(Separator, StringSplitOptions.RemoveEmptyEntries)];
            return PartInstaller.AllParts.Where(part => names.Contains(part.Id.Entry)).ToList();
        }
    }

    public IReadOnlyList<BossDiscId> OwnedDiscs
    {
        get
        {
            List<BossDiscId> discs = [];
            foreach (string raw in SuperAxebotBossDiscs.Split(Separator, StringSplitOptions.RemoveEmptyEntries))
            {
                if (BossDiscCatalog.TryParse(raw, out BossDiscId disc) && !discs.Contains(disc))
                {
                    discs.Add(disc);
                }
            }

            return discs;
        }
    }

    public bool HasDisc(BossDiscId disc) => OwnedDiscs.Contains(disc);

    public void AddPart(AxebotPart part)
    {
        if (OwnedParts.All(owned => owned.Id != part.Id))
        {
            SuperAxebotOwnedParts = string.Join(Separator,
                OwnedParts.Select(owned => owned.Id.Entry).Append(part.Id.Entry));
            foreach (IllegalModKit kit in Owner?.Relics.OfType<IllegalModKit>() ?? [])
            {
                kit.NotifyPartCountChanged();
            }
        }
    }

    public bool AddDisc(BossDiscId disc)
    {
        if (HasDisc(disc))
        {
            return false;
        }

        SuperAxebotBossDiscs = string.Join(Separator,
            OwnedDiscs.Select(d => d.ToString()).Append(disc.ToString()));
        InvokeDisplayAmountChanged();
        return true;
    }

    public override Task AfterObtained()
    {
        // Only mixed parties need starter arms. All-Axebot parties draw their own parts at Dead Stock.
        if (GetType() == typeof(SuperheatedFurnace)
            && Owner.RunState.Players.Count > 1
            && !AxebotParty.Allows(Owner.RunState)
            && OwnedParts.Count == 0)
        {
            GrantAndDockStartingSlot(PartSlot.Strike);
            GrantAndDockStartingSlot(PartSlot.Defend);
        }

        return Task.CompletedTask;
    }

    private void GrantAndDockStartingSlot(PartSlot slot)
    {
        List<AxebotPart> pool = PartInstaller.AllParts.Where(part => part.Slot == slot).ToList();
        if (pool.Count == 0)
        {
            return;
        }

        int totalWeight = pool.Sum(part => part.OfferWeight);
        int roll = Owner.PlayerRng.Rewards.NextInt(totalWeight);
        int index = 0;
        while (roll >= pool[index].OfferWeight)
        {
            roll -= pool[index].OfferWeight;
            index++;
        }

        AxebotPart gained = pool[index];
        AddPart(gained);
        PartInstaller.Dock(Owner, slot, gained);
    }

    public override bool TryModifyRestSiteOptions(Player player, ICollection<RestSiteOption> options)
    {
        if (player != Owner || !AxebotParty.Allows(player.RunState))
        {
            return false;
        }

        options.Add(new ModifyRestSiteOption(player));
        return true;
    }

    public override bool TryModifyCardBeingAddedToDeckLate(CardModel card, out CardModel? newCard)
    {
        newCard = null;
        if (card.Owner == Owner)
        {
            PartInstaller.ApplyDockedPart(Owner, card);
        }

        return false;
    }

    /// <summary>The merchant and the boss reward both deliver the same single-use card. The game's
    /// synchronized card acquisition opens the pack on every peer, only after the owner takes it.</summary>
    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? source)
    {
        if (card is WeaponPack && card.Owner == Owner && card.Pile?.Type == PileType.Deck)
        {
            card.RemoveFromCurrentPile();
            card.RemoveFromState();
            PartSlot? preferred = null;
            if (Owner.RunState.CurrentRoom?.RoomType == RoomType.Boss)
            {
                IReadOnlyList<AxebotPart> parts = OwnedParts;
                int strike = parts.Count(part => part.Slot == PartSlot.Strike);
                int defend = parts.Count - strike;
                if (strike != defend) preferred = strike < defend ? PartSlot.Strike : PartSlot.Defend;
            }

            if (SalvagedArm.GrantPart(Owner, this, preferred) != null)
            {
                Flash();
            }
        }

        return Task.CompletedTask;
    }

    public override Task AfterCardGeneratedForCombat(CardModel card, Player? creator)
    {
        if (card.Owner == Owner)
        {
            PartInstaller.ApplyDockedPart(Owner, card);
        }

        return Task.CompletedTask;
    }

    public override Task AfterCombatVictory(CombatRoom room)
    {
        if (room.RoomType != RoomType.Boss)
        {
            return Task.CompletedTask;
        }

        BossDiscId? disc = BossDiscCatalog.MatchFromCombat(room)
            ?? BossDiscCatalog.PickFallbackForAct(Owner.RunState.CurrentActIndex, OwnedDiscs, Owner.PlayerRng.Rewards);
        if (disc is { } gained && AddDisc(gained))
        {
            Flash();
        }

        return Task.CompletedTask;
    }

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != CombatSide.Player)
        {
            return;
        }

        BlockingPlayerChoiceContext choiceContext = new();
        bool isFirstTurn = combatState.RoundNumber == 1;

        if (isFirstTurn || VigorPerTurn)
        {
            Flash();
            await PowerCmd.Apply<VigorPower>(choiceContext, Owner.Creature, VigorAmount, Owner.Creature, null);
        }

        if (OwnedDiscs.Count == 0)
        {
            return;
        }

        if (isFirstTurn)
        {
            bool triggered = false;
            if (HasDisc(BossDiscId.Vantom))
            {
                await PowerCmd.Apply<SlipperyPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, null);
                triggered = true;
            }

            if (HasDisc(BossDiscId.TheKin))
            {
                await StockCmd.Stock(choiceContext, Owner, 3m, this);
                triggered = true;
            }

            if (triggered)
            {
                Flash();
            }
        }
    }

    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer,
        CardModel? cardSource, CardPlay? cardPlay)
    {
        if (dealer != Owner.Creature || cardSource == null)
        {
            return 0m;
        }

        decimal bonus = 0m;

        if (IsEruptionCard(cardSource) && props.IsPoweredAttack())
        {
            if (HasDisc(BossDiscId.SoulFysh))
            {
                bonus += 2m;
            }

            if (HasDisc(BossDiscId.TheInsatiable))
            {
                bonus += 4m;
            }

            if (HasDisc(BossDiscId.WaterfallGiant))
            {
                bonus += Math.Floor(Owner.Creature.Block / 2m);
            }

            if (HasDisc(BossDiscId.EmperorCrab))
            {
                bonus += 2m;
            }
        }

        if (cardSource.Tags.Contains(CardTag.Strike) || (AppliesArmsToEruption && IsEruptionCard(cardSource)))
        {
            AxebotPart? strikeArm = PartInstaller.Docked(Owner, PartSlot.Strike);
            if (strikeArm != null && cardSource.Enchantment?.Id != strikeArm.Id
                && !IsUnattachedOnceSpent(cardSource, strikeArm))
            {
                bonus += strikeArm.EnchantDamageAdditive(amount, props);
            }
        }

        return bonus;
    }

    public override decimal ModifyBlockAdditive(Creature target, decimal block, ValueProp props, CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (target != Owner.Creature || cardSource == null || !cardSource.Tags.Contains(CardTag.Defend)
            || !props.IsPoweredCardOrMonsterMoveBlock())
        {
            return 0m;
        }

        AxebotPart? defendArm = PartInstaller.Docked(Owner, PartSlot.Defend);
        if (defendArm != null && cardSource.Enchantment?.Id != defendArm.Id)
        {
            return defendArm.EnchantBlockAdditive(block);
        }

        return 0m;
    }

    public override async Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target,
        DamageResult result, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target != Owner.Creature
            || result.UnblockedDamage >= 1
            || dealer == null
            || dealer.Side == Owner.Creature.Side)
        {
            return;
        }

        if (!props.IsPoweredAttack() && result.WasFullyBlocked)
        {
            return;
        }

        // Vanilla SlipperyPower only decrements when UnblockedDamage >= 1, which turns Slippery + Tungsten Rod
        // (1 -> 0 HP lost) into permanent invincibility. Consume Axebot's Slippery on any enemy attack/hit even
        // when damage is blocked, nullified, or reduced to 0.
        if (Owner.Creature.GetPower<SlipperyPower>() is { Amount: > 0 } slippery)
        {
            await PowerCmd.Decrement(slippery);
        }
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        CardModel card = cardPlay.Card;
        if (card.Owner != Owner)
        {
            return;
        }

        bool eruptionArms = AppliesArmsToEruption && IsEruptionCard(card);
        if (card.Tags.Contains(CardTag.Strike) || eruptionArms)
        {
            await TriggerUnattachedPartAsync(choiceContext, cardPlay, PartInstaller.Docked(Owner, PartSlot.Strike));
        }

        if (card.Tags.Contains(CardTag.Defend) || eruptionArms)
        {
            await TriggerUnattachedPartAsync(choiceContext, cardPlay, PartInstaller.Docked(Owner, PartSlot.Defend));
        }

        Moves.AxebotMoveCmd.AfterAction(Owner);
    }

    internal bool TryConsumeCrusherThisTurn(ICombatState combatState)
    {
        if (combatState == _crusherTurnCombat && combatState.RoundNumber == _crusherTurnRound)
        {
            return false;
        }

        _crusherTurnCombat = combatState;
        _crusherTurnRound = combatState.RoundNumber;
        return true;
    }

    internal bool IsUnattachedOnceSpent(CardModel card, AxebotPart arm)
    {
        if (!arm.OncePerCard)
        {
            return false;
        }

        ICombatState? cs = Owner.Creature.CombatState;
        return cs != null && cs == _dualTagOnceCombat && _dualTagOnceUsed.Contains((card, arm.Id));
    }

    private async Task TriggerUnattachedPartAsync(PlayerChoiceContext choiceContext, CardPlay cardPlay,
        AxebotPart? arm)
    {
        if (arm == null || cardPlay.Card.Enchantment?.Id == arm.Id)
        {
            return;
        }

        if (arm.OncePerCard)
        {
            ICombatState? cs = Owner.Creature.CombatState;
            if (cs != _dualTagOnceCombat)
            {
                _dualTagOnceCombat = cs;
                _dualTagOnceUsed.Clear();
            }

            if (!_dualTagOnceUsed.Add((cardPlay.Card, arm.Id)))
            {
                return;
            }
        }

        AxebotPart temp = (AxebotPart)arm.ToMutable();
        temp.Card = cardPlay.Card;
        await temp.OnPlay(choiceContext, cardPlay);
    }
}
