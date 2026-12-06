using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace SuperAxebot.SuperAxebotCode.Commands;

/// <summary>
/// Cross-version compatibility wrappers so a single SuperAxebot.dll binary runs cleanly on both
/// STS2 Stable (0.111.0) and Beta (0.114.0+) without MissingMethodException on newly added optional parameters
/// or Beta-only helper APIs.
/// </summary>
public static class CompatCmd
{
    private static readonly MethodInfo? DamageMany8 = FindDamageMany(8);
    private static readonly MethodInfo? DamageMany7 = FindDamageMany(7);
    private static readonly MethodInfo? Kill3 = typeof(CreatureCmd).GetMethod(
        nameof(CreatureCmd.Kill),
        BindingFlags.Public | BindingFlags.Static,
        binder: null,
        [typeof(Creature), typeof(CardModel), typeof(bool)],
        modifiers: null);
    private static readonly MethodInfo? DamagePreview7 = typeof(CreatureCmd).GetMethod(
        "GetDamageResultsPreview",
        BindingFlags.Public | BindingFlags.Static,
        binder: null,
        [
            typeof(IRunState), typeof(ICombatState), typeof(Creature), typeof(decimal),
            typeof(ValueProp), typeof(Creature), typeof(CardModel)
        ],
        modifiers: null);
    private static readonly MethodInfo? SetIsInteractable2 = typeof(NCreature).GetMethod(
        "SetIsInteractable",
        BindingFlags.Public | BindingFlags.Instance,
        binder: null,
        [typeof(bool), typeof(bool)],
        modifiers: null);
    private static readonly MethodInfo? ToggleIsInteractable1 = typeof(NCreature).GetMethod(
        "ToggleIsInteractable",
        BindingFlags.Public | BindingFlags.Instance,
        binder: null,
        [typeof(bool)],
        modifiers: null);

    private static MethodInfo? FindDamageMany(int paramCount)
    {
        foreach (MethodInfo method in typeof(CreatureCmd).GetMethods(BindingFlags.Public | BindingFlags.Static))
        {
            if (method.Name != nameof(CreatureCmd.Damage))
            {
                continue;
            }

            ParameterInfo[] p = method.GetParameters();
            if (p.Length != paramCount)
            {
                continue;
            }

            if (p[0].ParameterType == typeof(PlayerChoiceContext)
                && p[1].ParameterType == typeof(IEnumerable<Creature>)
                && p[2].ParameterType == typeof(decimal)
                && p[3].ParameterType == typeof(ValueProp)
                && p[4].ParameterType == typeof(Creature)
                && p[5].ParameterType == typeof(CardModel)
                && p[6].ParameterType == typeof(CardPlay))
            {
                return method;
            }
        }

        return null;
    }

    /// <summary>
    /// Calls <c>CreatureCmd.Damage(choiceContext, targets, amount, props, dealer, cardSource, cardPlay)</c>
    /// across both Stable (7-param) and Beta (8-param with <see cref="ModifyDamageHookType"/>).
    /// </summary>
    public static Task<IEnumerable<DamageResult>> DamageMany(
        PlayerChoiceContext choiceContext,
        IEnumerable<Creature> targets,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (DamageMany8 != null)
        {
            object? result = DamageMany8.Invoke(null,
                [choiceContext, targets, amount, props, dealer, cardSource, cardPlay, ModifyDamageHookType.All]);
            return (Task<IEnumerable<DamageResult>>)result!;
        }

        if (DamageMany7 != null)
        {
            object? result = DamageMany7.Invoke(null,
                [choiceContext, targets, amount, props, dealer, cardSource, cardPlay]);
            return (Task<IEnumerable<DamageResult>>)result!;
        }

        return Task.FromResult<IEnumerable<DamageResult>>([]);
    }

    /// <summary>
    /// Calls <c>CreatureCmd.Kill(creature, cardSource, force)</c> on Beta 0.114.0+, falling back cleanly to
    /// <c>CreatureCmd.Kill(creature, force)</c> on Stable 0.111.0.
    /// </summary>
    public static Task Kill(Creature creature, CardModel? cardSource = null, bool force = false)
    {
        if (Kill3 != null)
        {
            return (Task)Kill3.Invoke(null, [creature, cardSource, force])!;
        }

        return CreatureCmd.Kill(creature, force);
    }

    /// <summary>
    /// Checks whether <paramref name="amount"/> damage would kill <paramref name="target"/>, using Beta's
    /// <c>CreatureCmd.GetDamageResultsPreview</c> when available and a direct HP/Block check on Stable.
    /// </summary>
    public static bool WouldKill(
        IRunState runState,
        ICombatState combatState,
        Creature target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (DamagePreview7 != null)
        {
            if (DamagePreview7.Invoke(null, [runState, combatState, target, amount, props, dealer, cardSource])
                is IEnumerable<DamageResult> results)
            {
                return results.Any(r => r.Receiver == target && r.WasTargetKilled);
            }
        }

        decimal effectiveThreshold = props.HasFlag(ValueProp.Unblockable)
            ? target.CurrentHp
            : target.CurrentHp + target.Block;
        return amount >= effectiveThreshold;
    }

    /// <summary>
    /// Toggles an <see cref="NCreature"/>'s interactability and health-bar visibility across both
    /// Stable 0.111.0 (<c>ToggleIsInteractable(bool)</c>) and Beta 0.114.0+ (<c>SetIsInteractable(bool, bool)</c>).
    /// Required on Stable because vanilla <c>NCombatRoom.AddCreature</c> disables non-Osty pets' health bars.
    /// </summary>
    public static void SetCreatureInteractable(NCreature creatureNode, bool on, bool changeVisibilityImmediately = true)
    {
        if (SetIsInteractable2 != null)
        {
            SetIsInteractable2.Invoke(creatureNode, [on, changeVisibilityImmediately]);
        }
        else if (ToggleIsInteractable1 != null)
        {
            ToggleIsInteractable1.Invoke(creatureNode, [on]);
        }
    }
}

/// <summary>
/// Cross-version death listener invoked from <see cref="AxebotAfterDeathHookPatch"/> on both
/// Stable 0.111.0 (4-param <c>AbstractModel.AfterDeath</c>) and Beta 0.114.0+ (5-param <c>AbstractModel.AfterDeath</c>).
/// </summary>
public interface IAxebotAfterDeathListener
{
    Task OnCreatureDiedAsync(PlayerChoiceContext choiceContext, Creature creature,
        bool wasRemovalPrevented, float deathAnimLength);
}

/// <summary>
/// Bridges <see cref="Hook.AfterDeath"/> across Stable 0.111.0 (5 params) and Beta 0.114.0+ (6 params)
/// without overriding <c>AbstractModel.AfterDeath</c> directly.
/// </summary>
[HarmonyPatch]
public static class AxebotAfterDeathHookPatch
{
    [HarmonyTargetMethod]
    public static MethodBase TargetMethod() =>
        typeof(Hook).GetMethod(nameof(Hook.AfterDeath), BindingFlags.Public | BindingFlags.Static)!;

    [HarmonyPostfix]
    public static void Postfix(
        ref Task __result,
        IRunState runState,
        ICombatState? combatState,
        Creature creature,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        __result = AfterOriginalAsync(__result, runState, combatState, creature, wasRemovalPrevented, deathAnimLength);
    }

    private static async Task AfterOriginalAsync(
        Task original,
        IRunState runState,
        ICombatState? combatState,
        Creature creature,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        await original;
        ulong? netId = LocalContext.NetId;
        if (!netId.HasValue)
        {
            return;
        }

        foreach (AbstractModel model in runState.IterateHookListeners(combatState).ToList())
        {
            if (model is not IAxebotAfterDeathListener listener)
            {
                continue;
            }

            HookPlayerChoiceContext choiceContext = new(model, netId.Value, combatState,
                combatState != null ? GameActionType.Combat : GameActionType.NonCombat);
            Task task = listener.OnCreatureDiedAsync(choiceContext, creature, wasRemovalPrevented, deathAnimLength);
            await choiceContext.AssignTaskAndWaitForPauseOrCompletion(task);
            model.InvokeExecutionFinished();
        }
    }
}
