using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>쉐도우 프로토콜 (Shadow Protocol): 1-cost — Playing any Strike while your companion is alive makes it strike for 5 (8+) too.</summary>
public sealed class ShadowProtocol() : SuperAxebotCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<ShadowProtocolPower>(5m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ShadowProtocolPower>(choiceContext, Owner.Creature,
            DynamicVars["ShadowProtocolPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["ShadowProtocolPower"].UpgradeValueBy(3m);
    }
}
