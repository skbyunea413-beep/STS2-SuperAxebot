using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>연쇄 돌격 (Chain Assault): Companion deals 7 (10+) damage, plus 1 extra hit per prior companion attack this turn.</summary>
public sealed class ChainAssault() : SuperAxebotCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    private const string BuddyDamageKey = "BuddyDamage";

    protected override bool ShouldGlowRedInternal => IsMutable && Owner != null && !StockCmd.IsBuddyAlive(Owner);

    protected override IEnumerable<DynamicVar> CanonicalVars => [new IntVar(BuddyDamageKey, 7m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));
        if (StockCmd.GetAliveBuddy(Owner) is not { } buddy)
        {
            return;
        }

        int hits = 1 + StockCmd.BuddyAttacksThisTurn(CombatState, Owner);
        for (int i = 0; i < hits; i++)
        {
            if (!buddy.IsAlive || !cardPlay.Target.IsAlive)
            {
                break;
            }

            await StockCmd.BuddyAttack(choiceContext, buddy, cardPlay.Target, DynamicVars[BuddyDamageKey].BaseValue);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars[BuddyDamageKey].UpgradeValueBy(3m);
    }
}
