using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Powers;
using SuperAxebot.SuperAxebotCode.Relics;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Parts;

/// <summary>Ghost Blade arm (the Spectral Knight's sword on the axe arm): Strikes ignore Block.</summary>
public sealed class GhostBladeArmPart : AxebotPart
{
    public override PartSlot Slot => PartSlot.Strike;
    public override AxebotRig.Graft Graft => WorkshopGrafts.GhostSword;
    public override PartRarity Rarity => PartRarity.Rare;

    public override bool HasExtraCardText => true;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.Static(StaticHoverTip.Block)];
}

/// <summary>
/// Marks powered card attacks from a <see cref="GhostBladeArmPart"/>-enchanted card (or via Dual Resonance / dual-tag)
/// as <see cref="ValueProp.Unblockable"/> inside <see cref="CreatureCmd.Damage"/>.
/// Dynamically targets Beta 0.114.0+'s 8-param <c>IEnumerable&lt;DamageTargetData&gt;</c> core overload or
/// Stable 0.111.0's 7-param <c>IEnumerable&lt;Creature&gt;</c> core overload.
/// </summary>
[HarmonyPatch]
internal static class GhostBladeUnblockablePatch
{
    private static MethodBase? Target => FindCoreDamageMethod();

    private static MethodBase? FindCoreDamageMethod()
    {
        MethodInfo? stableFallback = null;
        foreach (MethodInfo method in typeof(CreatureCmd).GetMethods(BindingFlags.Public | BindingFlags.Static))
        {
            if (method.Name != nameof(CreatureCmd.Damage))
            {
                continue;
            }

            ParameterInfo[] p = method.GetParameters();
            if (p.Length == 8
                && p[0].ParameterType == typeof(PlayerChoiceContext)
                && p[2].ParameterType == typeof(decimal)
                && p[3].ParameterType == typeof(ValueProp)
                && p[4].ParameterType == typeof(Creature)
                && p[5].ParameterType == typeof(CardModel)
                && p[6].ParameterType == typeof(CardPlay)
                && p[1].ParameterType != typeof(IEnumerable<Creature>))
            {
                return method;
            }

            if (p.Length == 7
                && p[0].ParameterType == typeof(PlayerChoiceContext)
                && p[1].ParameterType == typeof(IEnumerable<Creature>)
                && p[2].ParameterType == typeof(decimal)
                && p[3].ParameterType == typeof(ValueProp)
                && p[4].ParameterType == typeof(Creature)
                && p[5].ParameterType == typeof(CardModel)
                && p[6].ParameterType == typeof(CardPlay))
            {
                stableFallback = method;
            }
        }

        return stableFallback;
    }

    public static bool Prepare() => Target != null;

    public static MethodBase TargetMethod() => Target!;

    [HarmonyPrefix]
    private static void MakeUnblockable(ref ValueProp props, CardModel? cardSource)
    {
        if (cardSource == null || !props.IsPoweredAttack())
        {
            return;
        }

        if (cardSource.Enchantment is GhostBladeArmPart)
        {
            props |= ValueProp.Unblockable;
            return;
        }

        if (cardSource.Owner is { } owner
            && PartInstaller.Docked(owner, PartSlot.Strike) is GhostBladeArmPart
            && (cardSource.Tags.Contains(CardTag.Strike)
                || (cardSource.Tags.Contains(CardTag.Defend) && owner.Creature.HasPower<DualResonancePower>())
                || (SuperheatedFurnace.IsEruptionCard(cardSource)
                    && owner.Relics.OfType<SuperheatedFurnace>().FirstOrDefault()?.AppliesArmsToEruption == true)))
        {
            props |= ValueProp.Unblockable;
        }
    }
}
