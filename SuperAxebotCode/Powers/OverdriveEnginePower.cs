using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;

namespace SuperAxebot.SuperAxebotCode.Powers;

/// <summary>
/// 폭주 엔진 (Overdrive Engine): At the start of your turn, gain Energy, empower Great Eruption by 3 per stack,
/// and add a Burn into your Discard Pile per stack.
/// </summary>
public sealed class OverdriveEnginePower : SuperAxebotPower
{
    public const int ChargePerStack = 3;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromCard<Burn>()];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player || Owner.CombatState == null)
        {
            return;
        }

        Flash();
        await PlayerCmd.GainEnergy(Amount, player);
        await PowerCmd.Apply<FurnaceChargePower>(choiceContext, Owner, Amount * ChargePerStack, Owner, null);

        List<CardPileAddResult> results = [];
        for (int i = 0; i < Amount; i++)
        {
            CardModel burn = Owner.CombatState.CreateCard<Burn>(player);
            results.Add(await CardPileCmd.AddGeneratedCardToCombat(burn, PileType.Discard, player));
        }

        CardCmd.PreviewCardPileAdd(results);
    }
}
