using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>전자기 교란 (EMP Jam): Target enemy loses 7 (10+) Strength this turn. If your companion is alive, it deals 7 (10+) damage to the target. Exhaust.</summary>
public sealed class EmpJam() : SuperAxebotCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    private const string StrengthLossKey = "StrengthLoss";
    private const string BuddyDamageKey = "BuddyDamage";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar(StrengthLossKey, 7m), new IntVar(BuddyDamageKey, 7m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<StrengthPower>(), StockCmd.HoverTip()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));
        await PowerCmd.Apply<EnfeeblingTouchPower>(choiceContext, cardPlay.Target,
            DynamicVars[StrengthLossKey].BaseValue, Owner.Creature, this);

        if (StockCmd.GetAliveBuddy(Owner) is { } buddy && cardPlay.Target.IsAlive)
        {
            await StockCmd.BuddyAttack(choiceContext, buddy, cardPlay.Target,
                DynamicVars[BuddyDamageKey].BaseValue, this, cardPlay);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars[StrengthLossKey].UpgradeValueBy(3m);
        DynamicVars[BuddyDamageKey].UpgradeValueBy(3m);
    }
}
