using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>바겐 세일 (Bargain Sale): Multiplayer-only 1-cost Skill. ALL players Stock 12 (16+). Exhaust.</summary>
public sealed class BargainSale() : SuperAxebotCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.AllAllies)
{
    private const string StockKey = "Stock";

    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars => [new IntVar(StockKey, 12m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip(DynamicVars[StockKey])];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState == null)
        {
            return;
        }

        List<Player> players = CombatState.GetTeammatesOf(Owner.Creature)
            .Where(creature => creature is { IsAlive: true, IsPlayer: true } && creature.Player != null)
            .Select(creature => creature.Player!)
            .ToList();

        int amount = DynamicVars[StockKey].IntValue;
        foreach (Player player in players)
        {
            await StockCmd.Stock(choiceContext, player, amount, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars[StockKey].UpgradeValueBy(4m);
    }
}
