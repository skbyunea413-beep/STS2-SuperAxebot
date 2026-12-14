using Godot;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using SuperAxebot.SuperAxebotCode.Cards.Parts;
using SuperAxebot.SuperAxebotCode.Cards.Token;
using SuperAxebot.SuperAxebotCode.Parts;
using SuperAxebot.SuperAxebotCode.Shop;

namespace SuperAxebot.SuperAxebotCode.Relics;

/// <summary>
/// 쓸만한 팔 (Salvaged Arm): Event relic obtained from the guaranteed Act 1 Dead Stock event.
/// Grants 1 random unowned arm modification part on pickup (into storage, to be docked at a Rest Site),
/// previews the gained PartCard using the game's native card preview container, and carries the mechanic
/// explanation for Rest Site Modify and Boss Discs.
/// </summary>
public sealed class SalvagedArm : SuperAxebotRelic
{
    public override RelicRarity Rarity => RelicRarity.Event;

    // Hidden perk: an optional extra reward, not a slot in the normal boss card selection.
    public override bool TryModifyRewards(Player player, List<Reward> rewards, AbstractRoom? room)
    {
        if (player != Owner || room?.RoomType != RoomType.Boss || player.RunState.CurrentActIndex is not (0 or 1)
            || !AxebotParty.Allows(player.RunState) || WeaponPackStock.ArmsLeft(player) == 0)
            return false;

        WeaponPack pack = ModelDb.Card<WeaponPack>();
        if (rewards.OfType<SpecialCardReward>().Any(reward => reward.IsPopulated && reward.ToSerializable().SpecialCard?.Id == pack.Id))
            return false;

        rewards.Add(new SpecialCardReward(player.RunState.CreateCard(pack, player), player));
        return true;
    }

    public override Task AfterObtained()
    {
        if (Owner.Relics.OfType<SuperheatedFurnace>().FirstOrDefault() is { } furnace)
        {
            AxebotPart? gained = GrantRandomPart(Owner, furnace);
            if (gained != null)
            {
                Flash();
            }
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Grants one random unowned arm part weighted by <see cref="AxebotPart.OfferWeight"/> into storage
    /// (without auto-docking, so the player docks it at a Rest Site) and displays its <see cref="PartCard"/>
    /// briefly via the game's native card preview container.
    /// </summary>
    public static AxebotPart? GrantRandomPart(Player owner, SuperheatedFurnace furnace) =>
        GrantPart(owner, furnace, null);

    // Filter before rolling so every peer consumes exactly one reward roll, even for a specific arm.
    internal static AxebotPart? GrantPart(Player owner, SuperheatedFurnace furnace, PartSlot? preferred)
    {
        HashSet<ModelId> owned = [.. furnace.OwnedParts.Select(p => p.Id)];
        List<AxebotPart> remaining = PartInstaller.AllParts.Where(p => !owned.Contains(p.Id)).ToList();
        if (remaining.Count == 0)
        {
            return null;
        }

        if (preferred is { } slot && remaining.Any(part => part.Slot == slot))
        {
            remaining.RemoveAll(part => part.Slot != slot);
        }

        int totalWeight = remaining.Sum(p => p.OfferWeight);
        int roll = owner.PlayerRng.Rewards.NextInt(totalWeight);
        int index = 0;
        while (roll >= remaining[index].OfferWeight)
        {
            roll -= remaining[index].OfferWeight;
            index++;
        }

        AxebotPart gained = remaining[index];
        furnace.AddPart(gained);
        PreviewPartCard(owner, gained);
        return gained;
    }

    /// <summary>
    /// Displays the <see cref="PartCard"/> corresponding to <paramref name="part"/> in the game's native
    /// preview container (matching vanilla card-obtain previews without adding the card to the deck).
    /// </summary>
    public static void PreviewPartCard(Player owner, AxebotPart part)
    {
        if (!LocalContext.IsMe(owner) || NRun.Instance?.GlobalUi is not { } ui)
        {
            return;
        }

        PartCard? canonical = PartCard.All.FirstOrDefault(c => c.Part.Id == part.Id);
        if (canonical == null)
        {
            return;
        }

        Control? container = owner.RunState.CurrentRoom is EventRoom
            ? ui.EventCardPreviewContainer
            : ui.CardPreviewContainer;
        if (container == null)
        {
            return;
        }

        CardModel card = owner.RunState.CreateCard(canonical, owner);
        NCard? node = NCard.Create(card);
        if (node == null)
        {
            return;
        }

        container.AddChildSafely(node);
        node.UpdateVisuals(PileType.None, CardPreviewMode.Normal);

        Tween tween = node.CreateTween();
        tween.TweenProperty(node, "scale", Vector2.One, 0.25)
            .From(Vector2.Zero)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Cubic);
        tween.TweenInterval(1.8);
        tween.TweenProperty(node, "scale", new Vector2(0.85f, 0.85f), 0.35)
            .SetEase(Tween.EaseType.In)
            .SetTrans(Tween.TransitionType.Cubic);
        tween.Parallel().TweenProperty(node, "modulate:a", 0f, 0.35)
            .SetEase(Tween.EaseType.In)
            .SetTrans(Tween.TransitionType.Cubic);
        tween.TweenCallback(Callable.From(() => node.QueueFreeSafely()));
    }
}
