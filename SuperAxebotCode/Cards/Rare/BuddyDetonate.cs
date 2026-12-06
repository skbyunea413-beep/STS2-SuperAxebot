using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using SuperAxebot.SuperAxebotCode.Cards.Token;
using SuperAxebot.SuperAxebotCode.Commands;

namespace SuperAxebot.SuperAxebotCode.Cards.Rare;

/// <summary>
/// 동료 폭파 (Buddy Detonate): 1-cost Rare Exhaust — If your companion is alive, destroy it and add 1 (2+) Scrap
/// into your Draw Pile, Hand, and Discard Pile.
/// </summary>
public sealed class BuddyDetonate() : SuperAxebotCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override bool ShouldGlowGoldInternal => IsMutable && Owner != null && StockCmd.IsBuddyAlive(Owner);
    protected override bool ShouldGlowRedInternal => IsMutable && Owner != null && !StockCmd.IsBuddyAlive(Owner);

    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [StockCmd.HoverTip(), HoverTipFactory.FromCard<Scrap>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (StockCmd.GetAliveBuddy(Owner) is not { } buddy || CombatState == null)
        {
            return;
        }

        await CompatCmd.Kill(buddy, this);

        int count = DynamicVars.Cards.IntValue;
        List<CardPileAddResult> preview = [];
        for (int i = 0; i < count; i++)
        {
            preview.Add(await CardPileCmd.AddGeneratedCardToCombat(
                CombatState.CreateCard<Scrap>(Owner), PileType.Draw, Owner, CardPilePosition.Random));
            preview.Add(await CardPileCmd.AddGeneratedCardToCombat(
                CombatState.CreateCard<Scrap>(Owner), PileType.Discard, Owner));
            await CardPileCmd.AddGeneratedCardToCombat(
                CombatState.CreateCard<Scrap>(Owner), PileType.Hand, Owner);
        }

        CardCmd.PreviewCardPileAdd(preview);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
