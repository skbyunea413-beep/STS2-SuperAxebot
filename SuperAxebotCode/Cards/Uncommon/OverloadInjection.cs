using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using SuperAxebot.SuperAxebotCode.Cards.Basic;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>과부하 주입 (Overload Injection): Empower Great Eruption by 3 and double its damage this turn.</summary>
public sealed class OverloadInjection() : SuperAxebotCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<FurnaceChargePower>(3m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromCard<GreatEruptionCard>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<FurnaceChargePower>(choiceContext, Owner.Creature,
            DynamicVars["FurnaceChargePower"].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<OverloadEruptionPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
