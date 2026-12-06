using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Rooms;
using SuperAxebot.SuperAxebotCode.Cards.Ancient;
using SuperAxebot.SuperAxebotCode.Cards.Basic;
using SuperAxebot.SuperAxebotCode.Cards.Token;

namespace SuperAxebot.SuperAxebotCode.Relics;

/// <summary>열혈 부스터 (Hot-Blooded Booster): Rare relic — the first time you play Great Eruption each combat, gain 2 Energy.</summary>
public sealed class HotBloodedBooster : SuperAxebotRelic
{
    public const int EnergyGain = 2;

    private bool _usedThisCombat;

    public override RelicRarity Rarity => RelicRarity.Rare;
    public override int MerchantCost => 300;

    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(EnergyGain)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.ForEnergy(this),
        HoverTipFactory.FromCard<GreatEruptionCard>()
    ];

    private bool UsedThisCombat
    {
        get => _usedThisCombat;
        set
        {
            if (_usedThisCombat == value)
            {
                return;
            }

            AssertMutable();
            _usedThisCombat = value;
            Status = value ? RelicStatus.Disabled : RelicStatus.Normal;
        }
    }

    public override Task BeforeCombatStart()
    {
        UsedThisCombat = false;
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!CombatManager.Instance.IsInProgress || UsedThisCombat)
        {
            return;
        }

        if (cardPlay.Card.Owner != Owner || cardPlay.Card is not (GreatEruptionCard or GrandEruptionCard or GammaRayEruption))
        {
            return;
        }

        UsedThisCombat = true;
        Flash();
        await PlayerCmd.GainEnergy(EnergyGain, Owner);
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        UsedThisCombat = false;
        return Task.CompletedTask;
    }
}
