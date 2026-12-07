using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using SuperAxebot.SuperAxebotCode.Cards.Token;
using SuperAxebot.SuperAxebotCode.Commands;
using SuperAxebot.SuperAxebotCode.Companions;

namespace SuperAxebot.SuperAxebotCode.Powers;

/// <summary>무한 공장 (Infinite Factory): Once per turn, when your companion is destroyed, immediately Stock 8 and add 1 Scrap into your Hand.</summary>
public sealed class InfiniteFactoryPower : SuperAxebotPower, IAxebotAfterDeathListener
{
    public const int RespawnStock = 8;

    private bool _respawning;
    private bool _triggeredThisTurn;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [StockCmd.HoverTip(), HoverTipFactory.FromCard<Scrap>()];

    public override Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Side)
        {
            _triggeredThisTurn = false;
        }

        return Task.CompletedTask;
    }

    public async Task OnCreatureDiedAsync(PlayerChoiceContext choiceContext, Creature creature,
        bool wasRemovalPrevented, float deathAnimLength)
    {
        if (_respawning || _triggeredThisTurn || !CombatManager.Instance.IsInProgress
            || CombatManager.Instance.IsOverOrEnding || Owner.Player == null || !Owner.IsAlive)
        {
            return;
        }

        if (creature.Monster is not AxebotBuddy || creature.PetOwner != Owner.Player)
        {
            return;
        }

        _respawning = true;
        _triggeredThisTurn = true;
        try
        {
            Flash();
            await StockCmd.Stock(choiceContext, Owner.Player, RespawnStock * Amount, this);
            if (!CombatManager.Instance.IsOverOrEnding && Owner.IsAlive && Owner.CombatState is { } combatState)
            {
                for (int i = 0; i < Amount; i++)
                {
                    await CardPileCmd.AddGeneratedCardToCombat(
                        combatState.CreateCard<Scrap>(Owner.Player), PileType.Hand, Owner.Player);
                }
            }
        }
        finally
        {
            _respawning = false;
        }
    }
}
