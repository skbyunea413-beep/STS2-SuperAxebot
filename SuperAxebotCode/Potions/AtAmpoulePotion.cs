using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using SuperAxebot.SuperAxebotCode.Commands;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Potions;

/// <summary>초전자 앰플 (AT Ampoule): Rare potion — gain Barrier 25.</summary>
public sealed class AtAmpoulePotion : SuperAxebotPotion
{
    public const int BarrierAmount = 25;

    protected override string FallbackVanillaSprite => "ghost_in_a_jar";

    public override PotionRarity Rarity => PotionRarity.Rare;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars => [new IntVar("Barrier", BarrierAmount)];

    public override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<BarrierPower>()];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        NCombatRoom.Instance?.PlaySplashVfx(Owner.Creature, new Color("ffaa33"));
        await BarrierCmd.Apply(choiceContext, Owner.Creature, DynamicVars["Barrier"].BaseValue, Owner.Creature, null);
    }
}
