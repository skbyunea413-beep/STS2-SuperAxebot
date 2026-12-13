using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Cards.Common;

/// <summary>협공 타격 (Co-op Strike): 1-cost Strike; if your companion is alive, it also deals its own strike (unaffected by player Strength/Weak).</summary>
public sealed class CoopStrike() : SuperAxebotCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    private const string BuddyDamageKey = "BuddyDamage";

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(6m, ValueProp.Move), new IntVar(BuddyDamageKey, 6m)];

    protected override bool ShouldGlowGoldInternal => IsMutable && Owner != null && StockCmd.IsBuddyAlive(Owner);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (StockCmd.GetAliveBuddy(Owner) is { } buddy && cardPlay.Target.IsAlive)
        {
            await StockCmd.BuddyAttack(choiceContext, buddy, cardPlay.Target, DynamicVars[BuddyDamageKey].BaseValue);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars[BuddyDamageKey].UpgradeValueBy(2m);
    }
}
