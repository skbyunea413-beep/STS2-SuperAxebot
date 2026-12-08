using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Cards;
using SuperAxebot.SuperAxebotCode.Cards.Basic;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Cards.Rare;

/// <summary>폭주 엔진 (Overdrive Engine): 1-cost (Innate+) Power — At the start of each turn, gain 1 Energy, empower Great Eruption by 3, and add a Burn to Discard.</summary>
public sealed class OverdriveEngine() : SuperAxebotCard(1, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new PowerVar<OverdriveEnginePower>(1m), new EnergyVar(1)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [EnergyHoverTip, HoverTipFactory.FromCard<GreatEruptionCard>(), HoverTipFactory.FromCard<Burn>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<OverdriveEnginePower>(choiceContext, Owner.Creature,
            DynamicVars["OverdriveEnginePower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}
