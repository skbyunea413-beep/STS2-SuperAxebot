using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using SuperAxebot.SuperAxebotCode.Cards.Basic;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Potions;

/// <summary>고열 윤활유 (Molten Oil): Common potion — your next Great Eruption deals +12 damage.</summary>
public sealed class MoltenOilPotion : SuperAxebotPotion
{
    public const int ChargeAmount = 12;

    protected override string FallbackVanillaSprite => "fire_potion";

    public override PotionRarity Rarity => PotionRarity.Common;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars => [new IntVar("Charge", ChargeAmount)];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<GreatEruptionCard>(),
        HoverTipFactory.FromPower<FurnaceChargePower>()
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        NCombatRoom.Instance?.PlaySplashVfx(Owner.Creature, new Color("ff6a2b"));
        await PowerCmd.Apply<FurnaceChargePower>(choiceContext, Owner.Creature, DynamicVars["Charge"].BaseValue,
            Owner.Creature, null);
    }
}
