using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Cards.Rare;

/// <summary>철벽 돌격 (Armored Charge): 1-cost — If your companion is alive, it attacks the target for its current HP + 4 (8+).</summary>
public sealed class ArmoredCharge() : SuperAxebotCard(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
{
    private const string BonusKey = "Bonus";

    protected override bool ShouldGlowRedInternal => IsMutable && Owner != null && !StockCmd.IsBuddyAlive(Owner);
    protected override bool ShouldGlowGoldInternal => IsMutable && Owner != null && StockCmd.IsBuddyAlive(Owner);

    protected override IEnumerable<DynamicVar> CanonicalVars => [new IntVar(BonusKey, 4m)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));
        if (StockCmd.GetAliveBuddy(Owner) is not { } buddy)
        {
            return;
        }

        decimal damage = buddy.CurrentHp + DynamicVars[BonusKey].BaseValue;
        await StockCmd.BuddyAttack(choiceContext, buddy, cardPlay.Target, damage);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[BonusKey].UpgradeValueBy(4m);
    }
}
