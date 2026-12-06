using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using SuperAxebot.SuperAxebotCode.Cards.Basic;
using SuperAxebot.SuperAxebotCode.Cards.Token;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Cards.Rare;

/// <summary>연쇄 점화 (Chain Ignition): Power — Whenever you play a Scrap, increase Great Eruption's damage by 5 (8+) this combat.</summary>
public sealed class ChainIgnition() : SuperAxebotCard(1, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<ChainIgnitionPower>(5m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromCard<Scrap>(), HoverTipFactory.FromCard<GreatEruptionCard>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ChainIgnitionPower>(choiceContext, Owner.Creature,
            DynamicVars["ChainIgnitionPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["ChainIgnitionPower"].UpgradeValueBy(3m);
    }
}
