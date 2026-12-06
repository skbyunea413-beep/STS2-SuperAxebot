using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Cards.Rare;

/// <summary>비상 출력 (Emergency Output): Can only be played while your companion is alive. Your companion loses 5 HP; gain 2 (3+) Energy and 3 (5+) Vigor.</summary>
public sealed class EmergencyOutput() : SuperAxebotCard(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override bool IsPlayable => !IsMutable || Owner == null || StockCmd.IsBuddyAlive(Owner);

    protected override bool ShouldGlowRedInternal => IsMutable && Owner != null && !StockCmd.IsBuddyAlive(Owner);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new HpLossVar(5m), new EnergyVar(2), new PowerVar<VigorPower>(3m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [StockCmd.HoverTip(), EnergyHoverTip, HoverTipFactory.FromPower<VigorPower>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (StockCmd.GetAliveBuddy(Owner) is not { } buddy)
        {
            return;
        }

        await CreatureCmd.Damage(choiceContext, buddy, DynamicVars.HpLoss.BaseValue,
            ValueProp.Unblockable | ValueProp.Unpowered | ValueProp.Move, Owner.Creature, this, cardPlay);
        await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
        await PowerCmd.Apply<VigorPower>(choiceContext, Owner.Creature,
            DynamicVars["VigorPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Energy.UpgradeValueBy(1m);
        DynamicVars["VigorPower"].UpgradeValueBy(2m);
    }
}
