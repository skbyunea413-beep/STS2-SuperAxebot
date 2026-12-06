using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using SuperAxebot.SuperAxebotCode.Parts;

namespace SuperAxebot.SuperAxebotCode.Cards.Parts;

/// <summary>
/// A card that stands for a part when the player is offered parts (the game's "choose a card" screen shows
/// cards). It never enters the deck and cannot be played.
/// </summary>
public abstract class PartCard(CardType type) : SuperAxebotCard(0, type, CardRarity.Token, TargetType.None)
{
    /// <summary>The canonical part this card stands for.</summary>
    public abstract AxebotPart Part { get; }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable];

    public override int MaxUpgradeLevel => 0;

    public override bool CanBeGeneratedInCombat => false;

    public override bool CanBeGeneratedByModifiers => false;

    protected override IEnumerable<IHoverTip> ExtraHoverTips => Part.HoverTips;

    /// <summary>Every part card, in a fixed order (the same on every machine).</summary>
    public static IReadOnlyList<PartCard> All =>
        ModelDb.AllCards.OfType<PartCard>().OrderBy(card => card.Id.Entry, StringComparer.Ordinal).ToList();
}

/// <summary>A part card for one particular part.</summary>
public abstract class PartCard<TPart>(CardType type) : PartCard(type) where TPart : AxebotPart
{
    public override AxebotPart Part => ModelDb.Enchantment<TPart>();
}
