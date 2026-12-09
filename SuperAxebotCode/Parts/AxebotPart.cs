using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using SuperAxebot.SuperAxebotCode.Cards.Basic;
using SuperAxebot.SuperAxebotCode.Extensions;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Parts;

/// <summary>Which arm a part is, and so which of the Axebot's eternal cards it powers up. The numbers match
/// the workshop screen's limbs (<see cref="AxebotRig.AxeArm"/>, <see cref="AxebotRig.HammerArm"/>).</summary>
public enum PartSlot
{
    /// <summary>The axe arm: every Strike.</summary>
    Strike = AxebotRig.AxeArm,

    /// <summary>The hammer arm: every Defend.</summary>
    Defend = AxebotRig.HammerArm
}

/// <summary>How hard an arm is to come by: how often it turns up when arms are offered (the rest site's
/// Modify). The four arms the mod began with are the strong ones, and Rare (the user's wish: "지금 있는것들을
/// 레어로"); the plainer arms that came after are Common and Uncommon.</summary>
public enum PartRarity
{
    Common,
    Uncommon,
    Rare
}

/// <summary>
/// A part: an arm that replaces one of the Axebot's own. While it is docked, every Strike (axe arm) or every
/// Defend (hammer arm) carries it. Parts are vanilla enchantments underneath, so the game already saves them
/// and draws them on the card. Unlike a vanilla enchantment a part can be taken off again (see
/// <see cref="PartInstaller"/>), so a part must not change the card in <c>OnEnchant</c> without undoing it in
/// <see cref="OnDetach"/>.
/// </summary>
public abstract class AxebotPart : CustomEnchantmentModel
{
    public abstract PartSlot Slot { get; }

    /// <summary>The other bot's piece this arm wears, as the workshop screen draws it.</summary>
    public abstract AxebotRig.Graft Graft { get; }

    public virtual PartRarity Rarity => PartRarity.Common;

    /// <summary>True for "first time played per combat" arms so resonance / dual-tagged triggers fire at most once per card.</summary>
    public virtual bool OncePerCard => false;

    /// <summary>The arm's share of the draw when arms are offered: a Common arm is six times as likely to come
    /// up as a Rare one, an Uncommon arm three times.</summary>
    public int OfferWeight => Rarity switch
    {
        PartRarity.Rare => 1,
        PartRarity.Uncommon => 3,
        _ => 6
    };

    // A small picture of the real arm, made by the preview project (tools/workshop_preview).
    protected override string CustomIconPath => $"enchantments/{GetType().Name.ToLowerInvariant()}.png".ImagePath();

    /// <summary>True for any Strike-tagged (axe arm) or Defend-tagged (hammer arm) card.</summary>
    public override bool CanEnchant(CardModel card)
    {
        return Slot == PartSlot.Strike
            ? card.Tags.Contains(CardTag.Strike)
            : card.Tags.Contains(CardTag.Defend);
    }

    public override bool CanEnchantCardType(CardType cardType)
    {
        return Slot == PartSlot.Strike ? cardType == CardType.Attack : cardType == CardType.Skill;
    }

    /// <summary>Called on the old part just before another part takes its place.</summary>
    public virtual void OnDetach()
    {
    }

    /// <summary>
    /// Resolves the living enemy target(s) hit by a Strike play so target-based arms (Stinger, Spike) also apply
    /// properly on AoE Strikes (e.g. Black Hole Strike, Spin Strike, Joint Sweep) where <c>cardPlay.Target</c> is null.
    /// </summary>
    protected IReadOnlyList<Creature> ResolveAttackTargets(CardPlay? cardPlay)
    {
        if (cardPlay?.Target is { IsAlive: true } aimed)
        {
            return [aimed];
        }

        if (cardPlay?.Target != null)
        {
            return [];
        }

        List<Creature> alive = Card.Owner.Creature.CombatState?.HittableEnemies
            .Where(enemy => enemy.IsAlive)
            .ToList() ?? [];
        if (alive.Count == 0)
        {
            return [];
        }

        if (Card.TargetType == TargetType.AllEnemies)
        {
            return alive;
        }

        return [alive[Card.Owner.RunState.Rng.CombatTargets.NextInt(alive.Count)]];
    }
}
