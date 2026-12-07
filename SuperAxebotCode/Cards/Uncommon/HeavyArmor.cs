using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using SuperAxebot.SuperAxebotCode.Cards.Token;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>중량 장갑 (Heavy Armor): Power — Scrap cards grant +2 (+3) additional Block. Add 1 Scrap into your Hand.</summary>
public sealed class HeavyArmor() : SuperAxebotCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<HeavyArmorPower>(2m)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromCard<Scrap>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<HeavyArmorPower>(choiceContext, Owner.Creature,
            DynamicVars["HeavyArmorPower"].BaseValue, Owner.Creature, this);

        if (CombatState != null)
        {
            await CardPileCmd.AddGeneratedCardToCombat(
                CombatState.CreateCard<Scrap>(Owner), PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["HeavyArmorPower"].UpgradeValueBy(1m);
    }
}
