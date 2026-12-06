using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>예비기 교체 (Hot Swap): If your companion is alive, gain Block equal to its current HP and heal it for 6 (10+) HP.</summary>
public sealed class HotSwap() : SuperAxebotCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    private const string HealKey = "Heal";

    public override bool GainsBlock => true;
    protected override bool ShouldGlowGoldInternal => IsMutable && Owner != null && StockCmd.IsBuddyAlive(Owner);
    protected override bool ShouldGlowRedInternal => IsMutable && Owner != null && !StockCmd.IsBuddyAlive(Owner);

    protected override IEnumerable<DynamicVar> CanonicalVars => [new IntVar(HealKey, 6m)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (StockCmd.GetAliveBuddy(Owner) is not { } buddy)
        {
            return;
        }

        await CreatureCmd.GainBlock(Owner.Creature, buddy.CurrentHp, ValueProp.Move, cardPlay);
        await CreatureCmd.Heal(buddy, DynamicVars[HealKey].BaseValue);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[HealKey].UpgradeValueBy(4m);
    }
}
