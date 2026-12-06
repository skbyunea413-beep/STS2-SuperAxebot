using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>견제 돌격 (Buddy Fetch): 0-cost companion attack for 5 (8+) damage; if first time played this turn, draw 1 card.</summary>
public sealed class BuddyFetch() : SuperAxebotCard(0, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    private const string BuddyDamageKey = "BuddyDamage";

    protected override bool ShouldGlowRedInternal => IsMutable && Owner != null && !StockCmd.IsBuddyAlive(Owner);
    protected override bool ShouldGlowGoldInternal => IsMutable && Owner != null && StockCmd.IsBuddyAlive(Owner) && !PlayedThisTurn;

    protected override IEnumerable<DynamicVar> CanonicalVars => [new IntVar(BuddyDamageKey, 5m)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip()];

    private bool PlayedThisTurn => CombatState != null
        && CombatManager.Instance.History.CardPlaysFinished.Any(e =>
            e.HappenedThisTurn(CombatState) && e.CardPlay.Card == this);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));
        bool firstTime = !PlayedThisTurn;

        if (StockCmd.GetAliveBuddy(Owner) is { } buddy)
        {
            await StockCmd.BuddyAttack(choiceContext, buddy, cardPlay.Target, DynamicVars[BuddyDamageKey].BaseValue);
        }

        if (firstTime)
        {
            await CardPileCmd.Draw(choiceContext, 1m, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars[BuddyDamageKey].UpgradeValueBy(3m);
    }
}
