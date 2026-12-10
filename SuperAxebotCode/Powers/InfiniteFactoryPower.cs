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

/// <summary>무한 공장 (Infinite Factory): Whenever your companion is destroyed, immediately Stock 3 and add 1 Scrap into your Hand.</summary>
public sealed class InfiniteFactoryPower : SuperAxebotPower, IAxebotAfterDeathListener
{
    public const int RespawnStock = 3;

    private bool _respawning;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [StockCmd.HoverTip(), HoverTipFactory.FromCard<Scrap>()];

    public async Task OnCreatureDiedAsync(PlayerChoiceContext choiceContext, Creature creature,
        bool wasRemovalPrevented, float deathAnimLength)
    {
        if (_respawning || !CombatManager.Instance.IsInProgress
            || CombatManager.Instance.IsOverOrEnding || Owner.Player == null || !Owner.IsAlive)
        {
            return;
        }

        if (creature.Monster is not AxebotBuddy || creature.PetOwner != Owner.Player)
        {
            return;
        }

        _respawning = true;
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
