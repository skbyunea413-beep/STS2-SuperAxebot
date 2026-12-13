using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using SuperAxebot.SuperAxebotCode.Moves;
using SuperAxebot.SuperAxebotCode.Powers;

namespace SuperAxebot.SuperAxebotCode.Commands;

/// <summary>
/// Applies or raises a Super Robot style Barrier: negates attack hits at or below its threshold, reduces higher hits
/// by its threshold before shattering, and can always be upgraded to a higher threshold.
/// </summary>
public static class BarrierCmd
{
    /// <summary>Summons a Barrier of <paramref name="amount"/>, or replaces an existing weaker Barrier.</summary>
    public static async Task Apply(PlayerChoiceContext choiceContext, Creature target, decimal amount, Creature? applier,
        CardModel? cardSource)
    {
        if (amount <= 0m)
        {
            return;
        }

        if (target.GetPower<BarrierPower>() is { } existing)
        {
            if (amount > existing.Amount)
            {
                await PowerCmd.ModifyAmount(choiceContext, existing, amount - existing.Amount, applier, cardSource);
                existing.Pulse();
                await AxebotMoveCmd.BarrierUp(target);
            }

            return;
        }

        await PowerCmd.Apply<BarrierPower>(choiceContext, target, amount, applier, cardSource);
        await AxebotMoveCmd.BarrierUp(target);
    }

    /// <summary>Raises an active Barrier's threshold by <paramref name="delta"/>, or creates one if absent.</summary>
    public static async Task Raise(PlayerChoiceContext choiceContext, Creature target, decimal delta, Creature? applier,
        CardModel? cardSource)
    {
        if (delta <= 0m)
        {
            return;
        }

        if (target.GetPower<BarrierPower>() is { } existing)
        {
            await PowerCmd.ModifyAmount(choiceContext, existing, delta, applier, cardSource);
            existing.Pulse();
            await AxebotMoveCmd.BarrierUp(target);
        }
        else
        {
            await Apply(choiceContext, target, delta, applier, cardSource);
        }
    }
}
