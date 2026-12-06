using MegaCrit.Sts2.Core.Entities.Cards;
using SuperAxebot.SuperAxebotCode.Parts;

namespace SuperAxebot.SuperAxebotCode.Cards.Parts;

/// <summary>The card that stands for <see cref="CrossbowArmPart"/> when the player is offered arms.</summary>
public sealed class CrossbowArmPartCard() : PartCard<CrossbowArmPart>(CardType.Attack);
