using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.ValueProps;
using SuperAxebot.SuperAxebotCode.Cards.Rare;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Moves;

/// <summary>Choose the cut-in before damage. The card always executes its own attack exactly once.</summary>
internal static class GoldenHammerStrikeLink
{
    internal static async Task<bool> BeforeHit(GoldenHammerStrike card, CardPlay cardPlay)
    {
        var owner = card.Owner.Creature;
        if (owner.CombatState is not { } fight || !fight.HittableEnemies.Any()) return false;
        var foes = fight.HittableEnemies.ToList();
        bool finish = false;
        try
        {
            // Synchro Kick's preview, extended to the entire field including untargetable survivors.
            finish = !Hook.ShouldStopCombatFromEnding(fight)
                && fight.Enemies.Where(e => e.IsAlive).All(foes.Contains)
                && foes.All(target =>
                {
                    decimal preview = Hook.ModifyDamage(card.Owner.RunState, fight, target, owner,
                        card.DynamicVars.Damage.BaseValue, ValueProp.Move, card, cardPlay,
                        ModifyDamageHookType.All, CardPreviewMode.None, out _);
                    return CompatCmd.WouldKill(card.Owner.RunState, fight, target, preview, ValueProp.Move, owner, card)
                        && Hook.ShouldDie(card.Owner.RunState, fight, target, out _);
                });
        }
        catch (Exception exception)
        {
            MainFile.Logger.Warn($"Golden hammer preview unavailable: {exception.Message}");
        }

        try
        {
            await AxebotMoveCmd.GoldenHammerStrike(owner, foes, finish);
            return finish && AxebotMoveCmd.RollerPlaying(owner);
        }
        catch (Exception exception)
        {
            MainFile.Logger.Warn($"Golden hammer animation unavailable: {exception.Message}");
            return false;
        }
    }
}
