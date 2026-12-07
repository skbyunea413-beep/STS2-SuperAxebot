using MegaCrit.Sts2.Core.Entities.Cards;

namespace SuperAxebot.SuperAxebotCode.Cards.Token;

/// <summary>
/// 무기 카드팩 (Weapon Card Pack): what the Axebot's merchant sells where the colorless cards would be
/// (<see cref="Shop.WeaponPackStock"/>). It is a card only so that the shop's own card slot, price tag and
/// purchase can carry it. It never stays in the deck: the moment it arrives there the furnace opens it
/// (<see cref="Relics.SuperheatedFurnace.AfterCardChangedPiles"/>) and a random arm comes out.
/// </summary>
public sealed class WeaponPack() : SuperAxebotCard(0, CardType.Skill, CardRarity.Token, TargetType.None)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable];

    public override int MaxUpgradeLevel => 0;

    public override bool CanBeGeneratedInCombat => false;

    public override bool CanBeGeneratedByModifiers => false;
}
