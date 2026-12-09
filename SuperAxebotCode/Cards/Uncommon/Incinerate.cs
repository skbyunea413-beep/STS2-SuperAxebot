using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using SuperAxebot.SuperAxebotCode.Cards.Token;

namespace SuperAxebot.SuperAxebotCode.Cards.Uncommon;

/// <summary>폐기 소각 (Incinerate): Gain 3 (4+) Plating and Transform 1 non-Eternal card in your Hand into Scrap.</summary>
public sealed class Incinerate() : SuperAxebotCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<PlatingPower>(3m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<PlatingPower>(), HoverTipFactory.FromCard<Scrap>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<PlatingPower>(choiceContext, Owner.Creature,
            DynamicVars["PlatingPower"].BaseValue, Owner.Creature, this);

        IEnumerable<CardModel> picked = await CardSelectCmd.FromHand(
            choiceContext, Owner,
            new CardSelectorPrefs(CardSelectorPrefs.TransformSelectionPrompt, 1),
            c => !c.Keywords.Contains(CardKeyword.Eternal),
            this);

        foreach (CardModel card in picked)
        {
            await CardCmd.TransformTo<Scrap>(card);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["PlatingPower"].UpgradeValueBy(1m);
    }
}
