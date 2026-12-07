using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using SuperAxebot.SuperAxebotCode.Commands;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>절대 방벽 (Absolute Barrier): Deploy Barrier 14 (18+) for 1 turn, or raise an active Barrier by the same amount.</summary>
public sealed class AbsoluteBarrier() : SuperAxebotCard(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    private const string BarrierKey = "Barrier";

    protected override IEnumerable<DynamicVar> CanonicalVars => [new IntVar(BarrierKey, 14m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<BarrierPower>()];

    protected override bool ShouldGlowGoldInternal => IsMutable && Owner?.Creature.HasPower<BarrierPower>() == true;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await BarrierCmd.Raise(choiceContext, Owner.Creature, DynamicVars[BarrierKey].IntValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[BarrierKey].UpgradeValueBy(4m);
    }
}
