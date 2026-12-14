using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Cards.Rare;
using SuperAxebot.SuperAxebotCode.Companions;
using SuperAxebot.SuperAxebotCode.Moves;
using SuperAxebot.SuperAxebotCode.Moves.View;
using SuperAxebot.SuperAxebotCode.Powers;
using SuperAxebot.SuperAxebotCode.Relics;

namespace SuperAxebot.SuperAxebotCode.Commands;

/// <summary>
/// Handles the Stock (재고) companion resource: summons or strengthens the Axebot's reserve buddy using the
/// Axebot's entrance animations and Osty's damage-interception mechanic (DieForYouPower).
/// </summary>
public static class StockCmd
{
    private static readonly Vector2 BuddyOffset = new(355f, 10f);
    private static ICombatState? _trackedCombat;
    private static int _trackedRound = -1;
    private static readonly Dictionary<Player, int> BuddyAttacksByPlayer = [];
    private static ICombatState? _stockTrackedCombat;
    private static readonly Dictionary<Player, int> TotalStockByPlayer = [];

    /// <summary>Total Stock amount accumulated during the current combat for <paramref name="owner"/> (used by Golden Hammer Strike).</summary>
    public static int TotalStockThisCombat(ICombatState? combatState, Player? owner = null)
    {
        if (combatState == null || combatState != _stockTrackedCombat)
        {
            return 0;
        }

        if (owner != null)
        {
            return TotalStockByPlayer.GetValueOrDefault(owner, 0);
        }

        return TotalStockByPlayer.Values.Sum();
    }

    private static void RecordStockGain(Player summoner, int amount)
    {
        ICombatState? combatState = summoner.Creature.CombatState;
        if (combatState == null || amount <= 0)
        {
            return;
        }

        if (combatState != _stockTrackedCombat)
        {
            _stockTrackedCombat = combatState;
            TotalStockByPlayer.Clear();
        }

        TotalStockByPlayer[summoner] = TotalStockByPlayer.GetValueOrDefault(summoner, 0) + amount;

        if (summoner.PlayerCombatState != null)
        {
            foreach (GoldenHammerStrike hammer in summoner.PlayerCombatState.AllCards.OfType<GoldenHammerStrike>())
            {
                hammer.EnergyCost.AddThisCombat(-amount);
            }
        }
    }

    /// <summary>Number of companion attacks performed so far this turn for <paramref name="owner"/>.</summary>
    public static int BuddyAttacksThisTurn(ICombatState? combatState, Player? owner = null)
    {
        if (combatState == null || combatState != _trackedCombat || combatState.RoundNumber != _trackedRound)
        {
            return 0;
        }

        if (owner != null)
        {
            return BuddyAttacksByPlayer.GetValueOrDefault(owner, 0);
        }

        return BuddyAttacksByPlayer.Values.Sum();
    }

    private static void RecordBuddyAttack(ICombatState? combatState, Player? owner)
    {
        if (combatState == null || owner == null)
        {
            return;
        }

        if (combatState != _trackedCombat || combatState.RoundNumber != _trackedRound)
        {
            _trackedCombat = combatState;
            _trackedRound = combatState.RoundNumber;
            BuddyAttacksByPlayer.Clear();
        }

        BuddyAttacksByPlayer[owner] = BuddyAttacksByPlayer.GetValueOrDefault(owner, 0) + 1;
    }

    /// <summary>Bonus damage added to companion attacks from companion-specific powers and relics.</summary>
    public static decimal BuddyBonusDamage(Player? owner)
    {
        if (owner == null)
        {
            return 0m;
        }

        decimal powerBonus = owner.Creature.GetPowerAmount<SteelBondPower>();
        decimal relicBonus = owner.Relics.OfType<IllegalModKit>().Sum(r => r.BuddyDamageBonus);
        return powerBonus + relicBonus;
    }

    /// <summary>Static hover tip explaining the Stock (재고) keyword.</summary>
    public static IHoverTip HoverTip()
    {
        return new HoverTip(
            new LocString("static_hover_tips", "SUPERAXEBOT_STOCK.title"),
            new LocString("static_hover_tips", "SUPERAXEBOT_STOCK.description"));
    }

    /// <summary>Dynamic hover tip showing the exact Stock (재고) HP amount for a card.</summary>
    public static IHoverTip HoverTip(DynamicVar stockVar)
    {
        LocString title = new("static_hover_tips", "SUPERAXEBOT_STOCK_DYNAMIC.title");
        LocString desc = new("static_hover_tips", "SUPERAXEBOT_STOCK_DYNAMIC.description");
        title.Add("Stock", stockVar.IntValue);
        desc.Add("Stock", stockVar.IntValue);
        return new HoverTip(title, desc);
    }

    public static Creature? GetBuddy(Player player)
    {
        return player.Creature.CombatState?.Allies
            .FirstOrDefault(creature => creature.Monster is AxebotBuddy && creature.PetOwner == player);
    }

    public static Creature? GetAliveBuddy(Player player)
    {
        return GetBuddy(player) is { IsAlive: true } buddy ? buddy : null;
    }

    public static bool IsBuddyAlive(Player player) => GetAliveBuddy(player) != null;

    /// <summary>Summons the reserve Axebot with <paramref name="amount"/> HP, or increases its Max HP if alive.</summary>
    public static async Task<Creature?> Stock(PlayerChoiceContext choiceContext, Player summoner, decimal amount,
        AbstractModel? source = null)
    {
        if (amount <= 0m || summoner.Creature.CombatState == null)
        {
            return GetBuddy(summoner);
        }

        RecordStockGain(summoner, (int)amount);

        if (CombatManager.Instance.IsInProgress)
        {
            SfxCmd.Play(AxebotBuddy.RespawnSfxPath);
        }

        Creature? buddy = GetBuddy(summoner);
        if (buddy is { IsAlive: true })
        {
            await CreatureCmd.GainMaxHp(buddy, amount);
            RestoreVisual(buddy);
            return buddy;
        }

        bool isReviving = buddy != null;
        if (isReviving)
        {
            summoner.PlayerCombatState?.AddPetInternal(buddy!);
        }
        else
        {
            buddy = await PlayerCmd.AddPet<AxebotBuddy>(summoner);
        }

        // Heal can start the native revive itself. Keep the buddy out of sight during
        // setup, but let the game restore its UI, hitbox, powers and HP as usual.
        var body = NCombatRoom.Instance?.GetCreatureNode(buddy!)?.Body;
        var entrance = AxebotMoveCmd.NextArrival(summoner, body);
        Color tint = body?.Modulate ?? Colors.White;
        if (body != null) body.Modulate = new Color(tint, 0f);
        try
        {
            if (!isReviving)
            {
                await PowerCmd.Apply<DieForYouPower>(choiceContext, buddy!, 1m, null, null);
                NCombatRoom.Instance?.GetCreatureNode(buddy!)?.TrackBlockStatus(summoner.Creature);
            }
            PositionBuddy(summoner, buddy!);
            RestoreVisual(buddy!);
            await CreatureCmd.SetMaxHp(buddy!, amount);
            await CreatureCmd.Heal(buddy!, amount, isReviving);
        }
        finally
        {
            if (body != null && GodotObject.IsInstanceValid(body)) body.Modulate = tint;
        }

        if (buddy!.IsAlive && !AxebotMoveCmd.Arrive(buddy, entrance))
            await CreatureCmd.TriggerAnim(buddy, "Revive", 0f);
        return buddy;
    }

    /// <summary>
    /// Has the live companion strike a target (Shadow Partner / Bond attack).
    /// Deals damage with the companion as the dealer (just like Osty), so it ignores the player's
    /// Strength, Weak, and arm enchantments while still respecting target Vulnerable and companion powers.
    /// </summary>
    public static Task BuddyAttack(PlayerChoiceContext choiceContext, Creature buddy, Creature target,
        decimal damage, CardModel? cardSource = null, CardPlay? cardPlay = null) =>
        StrikeWithBuddy(choiceContext, buddy, target, damage, launch: false);

    /// <summary>Only the card's own hit launches the companion. Extra attacks from parts stay ordinary.</summary>
    public static Task LaunchBuddy(PlayerChoiceContext choiceContext, Creature buddy, Creature target) =>
        StrikeWithBuddy(choiceContext, buddy, target, buddy.CurrentHp, launch: true);

    private static async Task StrikeWithBuddy(PlayerChoiceContext choiceContext, Creature buddy, Creature target,
        decimal damage, bool launch)
    {
        if (!buddy.IsAlive || !target.IsAlive)
        {
            return;
        }

        BuddyArrival.Settle(NCombatRoom.Instance?.GetCreatureNode(buddy)?.Body);
        RecordBuddyAttack(buddy.CombatState, buddy.PetOwner);
        decimal total = damage + BuddyBonusDamage(buddy.PetOwner);
        AxebotMoves? charge = launch && buddy.PetOwner is { } player
            ? await AxebotMoveCmd.ArmoredCharge(player.Creature, buddy, target)
            : null;
        if (charge == null)
        {
            SfxCmd.Play(AxebotBuddy.AttackSfxPath);
            await CreatureCmd.TriggerAnim(buddy, "Attack", 0.2f);
            VfxCmd.PlayOnCreatureCenters([target], "vfx/vfx_attack_slash");
        }

        // The boot is only the launch. The companion deals its one normal hit at contact.
        try
        {
            await CreatureCmd.Damage(choiceContext, target, total, ValueProp.Move, buddy, null, null);
            if (charge != null) await AxebotMoveCmd.ArmoredChargeHome(charge);
        }
        catch
        {
            charge?.ArmoredCharge.Stop();
            throw;
        }
    }

    /// <summary>Has the live companion strike ALL hittable enemies (unaffected by player Strength/Weak).</summary>
    public static async Task BuddyAttackAll(PlayerChoiceContext choiceContext, Creature buddy,
        IReadOnlyList<Creature> enemies, decimal damage)
    {
        if (!buddy.IsAlive || enemies.Count == 0)
        {
            return;
        }

        BuddyArrival.Settle(NCombatRoom.Instance?.GetCreatureNode(buddy)?.Body);
        RecordBuddyAttack(buddy.CombatState, buddy.PetOwner);
        decimal total = damage + BuddyBonusDamage(buddy.PetOwner);
        SfxCmd.Play(AxebotBuddy.AttackSfxPath);
        await CreatureCmd.TriggerAnim(buddy, "Attack", 0.2f);
        VfxCmd.PlayOnCreatureCenters(enemies, "vfx/vfx_attack_slash");
        await CompatCmd.DamageMany(choiceContext, enemies, total, ValueProp.Move, buddy, null, null);
    }

    /// <summary>Restores the companion's hidden sprite after Buddy Barrage dismantles it.</summary>
    public static void RestoreVisual(Creature buddy)
    {
        if (NCombatRoom.Instance is not { } room)
        {
            return;
        }

        if (buddy.PetOwner != null
            && room.GetCreatureNode(buddy.PetOwner.Creature)?.Body is { } ownerBody
            && AxebotMoves.Of(ownerBody) is { } moves)
        {
            moves.BuddyBarrage.Rebuild();
            moves.BuddyGulp.Rebuild();
        }

        if (room.GetCreatureNode(buddy) is { } node)
        {
            Node2D visual = node.Body ?? (Node2D)node.Visuals;
            visual.Visible = true;
            if (buddy.PetOwner != null && LocalContext.IsMe(buddy.PetOwner))
            {
                CompatCmd.SetCreatureInteractable(node, on: true, changeVisibilityImmediately: true);
            }
        }
    }

    private static void PositionBuddy(Player summoner, Creature buddy)
    {
        if (NCombatRoom.Instance is not { } room)
        {
            return;
        }

        NCreature? playerNode = room.GetCreatureNode(summoner.Creature);
        NCreature? buddyNode = room.GetCreatureNode(buddy);
        if (playerNode != null && buddyNode != null)
        {
            buddyNode.Position = playerNode.Position + BuddyOffset;
            if (buddyNode.Body is { } buddyBody
                && summoner.Creature.GetPower<SurroundedPower>() is { } surrounded)
            {
                bool shouldFlip = (surrounded.Facing == SurroundedPower.Direction.Right && buddyBody.Scale.X > 0f)
                    || (surrounded.Facing == SurroundedPower.Direction.Left && buddyBody.Scale.X < 0f);
                if (shouldFlip)
                {
                    buddyBody.Scale *= new Vector2(-1f, 1f);
                }
            }
        }
    }
}
