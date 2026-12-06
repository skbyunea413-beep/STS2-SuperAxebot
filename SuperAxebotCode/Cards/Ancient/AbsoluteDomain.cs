using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using SuperAxebot.SuperAxebotCode.Commands;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Cards.Ancient;

/// <summary>
/// 절대영역 (Absolute Domain): Dusty Tome Ancient Power (3 cost).
/// Immediately deploys Barrier 25 (30+); at the start of each turn, deploys Barrier with 5 less until it fades.
/// </summary>
public sealed class AbsoluteDomain() : SuperAxebotCard(3, CardType.Power, CardRarity.Ancient, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<AbsoluteDomainPower>(25m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<BarrierPower>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        decimal amount = DynamicVars["AbsoluteDomainPower"].BaseValue;
        await BarrierCmd.Apply(choiceContext, Owner.Creature, amount, Owner.Creature, this);
        await PowerCmd.Apply<AbsoluteDomainPower>(choiceContext, Owner.Creature, amount, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["AbsoluteDomainPower"].UpgradeValueBy(5m);
    }
}
