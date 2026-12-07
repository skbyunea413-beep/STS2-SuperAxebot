using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>일제 출격 (Mass Deploy): X-cost Exhaust Skill — Stock 3 (5+) X times, and apply 1 Weak to ALL enemies X times.</summary>
public sealed class MassDeploy() : SuperAxebotCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.AllEnemies)
{
    private const string StockKey = "Stock";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override bool HasEnergyCostX => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar(StockKey, 3m), new PowerVar<WeakPower>(1m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [StockCmd.HoverTip(DynamicVars[StockKey]), HoverTipFactory.FromPower<WeakPower>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int x = ResolveEnergyXValue();
        if (x <= 0 || CombatState == null)
        {
            return;
        }

        for (int i = 0; i < x; i++)
        {
            await StockCmd.Stock(choiceContext, Owner, DynamicVars[StockKey].IntValue, this);
        }

        if (CombatState.HittableEnemies.Count > 0)
        {
            await PowerCmd.Apply<WeakPower>(choiceContext, CombatState.HittableEnemies,
                DynamicVars["WeakPower"].BaseValue * x, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars[StockKey].UpgradeValueBy(2m);
    }
}
