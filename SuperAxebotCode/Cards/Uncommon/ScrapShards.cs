using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>파편 산탄 (Scrap Shards): If companion is alive, it deals 12 (16+) to ALL enemies, you gain 12 (16+) Block, and companion is destroyed.</summary>
public sealed class ScrapShards() : SuperAxebotCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
{
    private const string BuddyDamageKey = "BuddyDamage";

    public override bool GainsBlock => true;
    protected override bool ShouldGlowRedInternal => IsMutable && Owner != null && !StockCmd.IsBuddyAlive(Owner);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar(BuddyDamageKey, 12m), new BlockVar(12m, ValueProp.Move)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState == null || StockCmd.GetAliveBuddy(Owner) is not { } buddy)
        {
            return;
        }

        await StockCmd.BuddyAttackAll(choiceContext, buddy, CombatState.HittableEnemies.ToList(),
            DynamicVars[BuddyDamageKey].BaseValue);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (buddy.IsAlive)
        {
            await CompatCmd.Kill(buddy, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars[BuddyDamageKey].UpgradeValueBy(4m);
        DynamicVars.Block.UpgradeValueBy(4m);
    }
}
