using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Cards.Rare;

/// <summary>동료 폭파 (Buddy Detonate): Destroy your companion and gain Block equal to 2x (3x+) its Max HP. Exhaust.</summary>
public sealed class BuddyDetonate() : SuperAxebotCard(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    private const string MultKey = "Mult";

    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override bool ShouldGlowRedInternal => IsMutable && Owner != null && !StockCmd.IsBuddyAlive(Owner);

    protected override IEnumerable<DynamicVar> CanonicalVars => [new IntVar(MultKey, 2m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (StockCmd.GetAliveBuddy(Owner) is not { } buddy)
        {
            return;
        }

        int block = buddy.MaxHp * DynamicVars[MultKey].IntValue;
        await CompatCmd.Kill(buddy, this);
        await CreatureCmd.GainBlock(Owner.Creature, block, ValueProp.Unpowered, cardPlay);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[MultKey].UpgradeValueBy(1m);
    }
}
