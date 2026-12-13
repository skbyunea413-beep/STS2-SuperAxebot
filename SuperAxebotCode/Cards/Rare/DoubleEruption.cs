using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using SuperAxebot.SuperAxebotCode.Cards.Basic;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Cards.Rare;

/// <summary>이중 분화 (Double Eruption): 3-cost (2-cost+) Power — Great Eruption triggers 1 additional time.</summary>
public sealed class DoubleEruption() : SuperAxebotCard(3, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<DoubleEruptionPower>(1m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromCard<GreatEruptionCard>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<DoubleEruptionPower>(choiceContext, Owner.Creature,
            DynamicVars["DoubleEruptionPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
