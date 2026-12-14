using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using SuperAxebot.SuperAxebotCode.Commands;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Cards.Rare;

/// <summary>합체 프로토콜 (Combine Protocol): 1-cost Rare Power — At the end of your turn, if your companion is alive, gain 4 (6+) Block.</summary>
public sealed class CombineProtocol() : SuperAxebotCard(1, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    private const string BlockKey = "Block";

    protected override IEnumerable<DynamicVar> CanonicalVars => [new IntVar(BlockKey, 4m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<CombineProtocolPower>(choiceContext, Owner.Creature,
            DynamicVars[BlockKey].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[BlockKey].UpgradeValueBy(2m);
    }
}
