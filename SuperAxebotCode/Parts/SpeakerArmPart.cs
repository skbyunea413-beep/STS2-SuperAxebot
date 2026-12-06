using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using SuperAxebot.SuperAxebotCode.Workshop.View;

namespace SuperAxebot.SuperAxebotCode.Parts;

/// <summary>Speaker arm (the Noisebot's speaker on the hammer arm): Defends weaken every enemy.</summary>
public sealed class SpeakerArmPart : AxebotPart
{
    public override PartSlot Slot => PartSlot.Defend;
    public override AxebotRig.Graft Graft => WorkshopGrafts.NoisebotSpeaker;
    public override PartRarity Rarity => PartRarity.Rare;

    public override bool HasExtraCardText => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<WeakPower>()];

    public override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay? cardPlay)
    {
        var enemies = Card.Owner.Creature.CombatState?.HittableEnemies;
        if (enemies != null && enemies.Count > 0)
        {
            await PowerCmd.Apply<WeakPower>(choiceContext, enemies, 1m, Card.Owner.Creature, Card);
        }
    }
}
