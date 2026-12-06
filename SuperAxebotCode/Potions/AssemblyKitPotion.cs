using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Potions;

/// <summary>조립 키트 (Assembly Kit): Uncommon potion — Stock 15.</summary>
public sealed class AssemblyKitPotion : SuperAxebotPotion
{
    public const int StockAmount = 15;

    protected override string FallbackVanillaSprite => "bone_brew";

    public override PotionRarity Rarity => PotionRarity.Uncommon;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars => [new IntVar("Stock", StockAmount)];

    public override IEnumerable<IHoverTip> ExtraHoverTips => [StockCmd.HoverTip(DynamicVars["Stock"])];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        NCombatRoom.Instance?.PlaySplashVfx(Owner.Creature, new Color("74b9ff"));
        await StockCmd.Stock(choiceContext, Owner, DynamicVars["Stock"].BaseValue, this);
    }
}
