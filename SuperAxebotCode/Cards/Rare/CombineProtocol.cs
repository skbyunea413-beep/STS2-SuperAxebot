using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using SuperAxebot.SuperAxebotCode.Commands;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Cards.Rare;

/// <summary>합체 프로토콜 (Combine Protocol): While your companion is alive, your attacks deal +3 (+5) damage and it heals 5 (7+) HP at end of turn.</summary>
public sealed class CombineProtocol() : SuperAxebotCard(2, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    private const string HealKey = "Heal";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new PowerVar<CombineProtocolPower>(3m), new IntVar(HealKey, 5m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<CombineProtocolPower>(choiceContext, Owner.Creature,
            DynamicVars["CombineProtocolPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["CombineProtocolPower"].UpgradeValueBy(2m);
        DynamicVars[HealKey].UpgradeValueBy(2m);
    }
}
