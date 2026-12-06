using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using SuperAxebot.SuperAxebotCode.Cards.Basic;
using SuperAxebot.SuperAxebotCode.Commands;
using SuperAxebot.SuperAxebotCode.Moves;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>
/// 부품 재활용 (Scrap Recycle): Swallows your companion into the furnace (Buddy Gulp animation) to empower
/// Great Eruption and gain 2 Energy.
/// </summary>
public sealed class ScrapRecycle() : SuperAxebotCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new PowerVar<FurnaceChargePower>(12m), new EnergyVar(2)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromCard<GreatEruptionCard>(), EnergyHoverTip];

    protected override bool ShouldGlowRedInternal => IsMutable && Owner != null && !StockCmd.IsBuddyAlive(Owner);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (StockCmd.GetAliveBuddy(Owner) is not { } buddy)
        {
            return;
        }

        await AxebotMoveCmd.BuddyGulp(Owner.Creature, buddy);
        await CompatCmd.Kill(buddy, this);
        await PowerCmd.Apply<FurnaceChargePower>(choiceContext, Owner.Creature,
            DynamicVars["FurnaceChargePower"].BaseValue, Owner.Creature, this);
        await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
        await AxebotMoveCmd.BuddyGulpDone();
    }

    protected override void OnUpgrade()
    {
        DynamicVars["FurnaceChargePower"].UpgradeValueBy(4m);
    }
}
