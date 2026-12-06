using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Cards.Ancient;
using SuperAxebot.SuperAxebotCode.Cards.Basic;
using SuperAxebot.SuperAxebotCode.Cards.Token;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Relics;

/// <summary>
/// 불법 개조 키트 (Illegal Mod Kit): Shop relic — for each owned modification part,
/// Great Eruption deals +4 damage and your Reserve Axebot deals +2 attack damage.
/// </summary>
public sealed class IllegalModKit : SuperAxebotRelic
{
    public const int EruptionDamagePerPart = 4;
    public const int BuddyDamagePerPart = 2;

    public override RelicRarity Rarity => RelicRarity.Shop;
    public override int MerchantCost => 260;

    public int OwnedPartCount =>
        Owner?.Relics.OfType<SuperheatedFurnace>().FirstOrDefault()?.OwnedParts.Count ?? 0;

    public decimal EruptionDamageBonus => OwnedPartCount * (decimal)EruptionDamagePerPart;
    public decimal BuddyDamageBonus => OwnedPartCount * (decimal)BuddyDamagePerPart;

    public override bool ShowCounter => OwnedPartCount > 0;
    public override int DisplayAmount => OwnedPartCount;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<GreatEruptionCard>(),
        StockCmd.HoverTip()
    ];

    public void NotifyPartCountChanged()
    {
        InvokeDisplayAmountChanged();
    }

    public override Task AfterObtained()
    {
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer,
        CardModel? cardSource, CardPlay? cardPlay)
    {
        if (dealer != Owner.Creature || !props.IsPoweredAttack())
        {
            return 0m;
        }

        if (cardSource is GreatEruptionCard or GrandEruptionCard or GammaRayEruption)
        {
            return EruptionDamageBonus;
        }

        return 0m;
    }
}
