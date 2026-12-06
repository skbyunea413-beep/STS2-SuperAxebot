using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using SuperAxebot.SuperAxebotCode.Commands;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>절대 방벽 (Absolute Barrier): Deploy Barrier 16 (22+) for 1 turn, or raise an active Barrier by +6 (+9).</summary>
public sealed class AbsoluteBarrier() : SuperAxebotCard(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    private const string BarrierKey = "Barrier";
    private const string BoostKey = "Boost";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar(BarrierKey, 16m), new IntVar(BoostKey, 6m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<BarrierPower>()];

    protected override bool ShouldGlowGoldInternal => IsMutable && Owner?.Creature.HasPower<BarrierPower>() == true;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.HasPower<BarrierPower>())
        {
            await BarrierCmd.Raise(choiceContext, Owner.Creature, DynamicVars[BoostKey].IntValue, Owner.Creature, this);
        }
        else
        {
            await BarrierCmd.Apply(choiceContext, Owner.Creature, DynamicVars[BarrierKey].IntValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars[BarrierKey].UpgradeValueBy(6m);
        DynamicVars[BoostKey].UpgradeValueBy(3m);
    }
}
