using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using SuperAxebot.SuperAxebotCode.Commands;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Cards.Rare;

/// <summary>위상 도약 (Phase Leap): Deploy Barrier 10 (14+). If your Barrier survives until your next turn, draw 2 cards and gain 1 Energy.</summary>
public sealed class PhaseLeap() : SuperAxebotCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    private const string BarrierKey = "Barrier";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar(BarrierKey, 10m), new CardsVar(2), new EnergyVar(1)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<BarrierPower>(), EnergyHoverTip];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await BarrierCmd.Apply(choiceContext, Owner.Creature, DynamicVars[BarrierKey].IntValue, Owner.Creature, this);
        await PowerCmd.Apply<PhaseLeapPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[BarrierKey].UpgradeValueBy(4m);
    }
}
