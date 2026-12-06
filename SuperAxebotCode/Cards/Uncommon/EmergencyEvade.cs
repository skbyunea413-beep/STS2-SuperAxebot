using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using SuperAxebot.SuperAxebotCode.Commands;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>긴급 회피 (Emergency Evade): Deploy Barrier 10 (14+) for 1 turn and draw 1 card.</summary>
public sealed class EmergencyEvade() : SuperAxebotCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    private const string BarrierKey = "Barrier";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar(BarrierKey, 10m), new CardsVar(1)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<BarrierPower>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await BarrierCmd.Apply(choiceContext, Owner.Creature, DynamicVars[BarrierKey].IntValue, Owner.Creature, this);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[BarrierKey].UpgradeValueBy(4m);
    }
}
