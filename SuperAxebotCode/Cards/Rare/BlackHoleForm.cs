using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using SuperAxebot.SuperAxebotCode.Cards.Ancient;
using SuperAxebot.SuperAxebotCode.Cards.Basic;
using SuperAxebot.SuperAxebotCode.Cards.Token;
using SuperAxebot.SuperAxebotCode.Parts;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Cards.Rare;

/// <summary>
/// 블랙홀 형상 (Black Hole Form): 3-cost Ethereal (non-Ethereal+) Form Power.
/// Transforms your basic Strikes into Black Hole Strike, basic Defends into Supernova Defend,
/// and Great Eruption / Grand Eruption into Gamma-Ray Eruption for the rest of combat.
/// </summary>
public sealed class BlackHoleForm() : SuperAxebotCard(3, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<BlackHoleStrike>(),
        HoverTipFactory.FromCard<SupernovaDefend>(),
        HoverTipFactory.FromCard<GammaRayEruption>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<BlackHoleFormPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);

        if (Owner.PlayerCombatState == null)
        {
            return;
        }

        List<CardModel> targets = Owner.PlayerCombatState.AllCards
            .Where(c => c.Pile != null && c.Pile.Type != PileType.Exhaust && IsCosmicEligible(c))
            .ToList();

        foreach (CardModel card in targets)
        {
            await TransformIfEligible(Owner, card);
        }
    }

    public static bool IsCosmicEligible(CardModel card) =>
        card is StrikeAxebot or DefendAxebot or GreatEruptionCard or GrandEruptionCard;

    public static async Task TransformIfEligible(Player owner, CardModel card)
    {
        if (!IsCosmicEligible(card) || owner.Creature.CombatState == null)
        {
            return;
        }

        CardModel replacement = card switch
        {
            StrikeAxebot => owner.Creature.CombatState.CreateCard<BlackHoleStrike>(owner),
            DefendAxebot => owner.Creature.CombatState.CreateCard<SupernovaDefend>(owner),
            _ => owner.Creature.CombatState.CreateCard<GammaRayEruption>(owner)
        };

        if (card.IsUpgraded)
        {
            CardCmd.Upgrade(replacement, CardPreviewStyle.None);
        }

        if (card.Enchantment is { } vanillaEnchantment and not AxebotPart
            && vanillaEnchantment.CanonicalInstance.CanEnchant(replacement))
        {
            CardCmd.Enchant(vanillaEnchantment.CanonicalInstance.ToMutable(), replacement, vanillaEnchantment.Amount);
        }

        PartInstaller.ApplyDockedPart(owner, replacement);
        await CardCmd.Transform(card, replacement, CardPreviewStyle.None);
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Ethereal);
    }
}
