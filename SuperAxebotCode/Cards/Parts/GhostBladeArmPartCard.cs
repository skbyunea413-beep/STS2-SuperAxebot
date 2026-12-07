using MegaCrit.Sts2.Core.Entities.Cards;
using SuperAxebot.SuperAxebotCode.Parts;

namespace SuperAxebot.SuperAxebotCode.Cards.Parts;

/// <summary>The card that stands for <see cref="GhostBladeArmPart"/> when the player is offered arms.</summary>
public sealed class GhostBladeArmPartCard() : PartCard<GhostBladeArmPart>(CardType.Attack);
