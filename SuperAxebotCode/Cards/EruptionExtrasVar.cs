using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using SuperAxebot.SuperAxebotCode.Cards.Basic;
using SuperAxebot.SuperAxebotCode.Discs;
using SuperAxebot.SuperAxebotCode.Parts;
using SuperAxebot.SuperAxebotCode.Powers;
using SuperAxebot.SuperAxebotCode.Relics;

namespace SuperAxebot.SuperAxebotCode.Cards;

/// <summary>
/// Dynamic summary of active combat/run enhancements on Great Eruption / Grand Eruption / Gamma-Ray Eruption
/// (Wide, multi-trigger repeats, Furnace Wall Block, Boss Disc effects, Primordial Furnace arm bonuses, and
/// out-of-combat flat damage bonuses that global combat hooks haven't evaluated yet).
/// Renders empty when no extra buffs are active so the base card stays clean.
/// </summary>
public sealed class EruptionExtrasVar() : StringVar("EruptionExtras", "")
{
    public override void UpdateCardPreview(CardModel card, CardPreviewMode previewMode, Creature? target,
        bool runGlobalHooks)
    {
        if (!card.IsMutable || card.Owner is not { } owner)
        {
            StringValue = "";
            return;
        }

        SuperheatedFurnace? furnace = owner.Relics.OfType<SuperheatedFurnace>().FirstOrDefault();
        List<string> tags = [];

        // Out of combat, DamageVar doesn't run global relic hooks, so surface permanent flat damage boosts here.
        if (!runGlobalHooks && furnace != null)
        {
            int flatDmg = 0;
            if (furnace.AppliesArmsToEruption && PartInstaller.Docked(owner, PartSlot.Strike) is ProngArmPart)
            {
                flatDmg += ProngArmPart.Bonus;
            }

            if (furnace.HasDisc(BossDiscId.CeremonialBeast))
            {
                flatDmg += 4;
            }

            if (furnace.HasDisc(BossDiscId.SoulFysh))
            {
                flatDmg += 6;
            }

            if (furnace.HasDisc(BossDiscId.TheInsatiable))
            {
                flatDmg += 10;
            }

            if (furnace.HasDisc(BossDiscId.EmperorCrab))
            {
                flatDmg += 6;
            }

            if (flatDmg > 0)
            {
                tags.Add(Tag("DMG", flatDmg));
            }
        }

        if (card is GreatEruptionCard && owner.Creature.HasPower<WideEruptionPower>())
        {
            tags.Add(Tag("WIDE"));
        }

        int repeats = 1
            + (runGlobalHooks ? owner.Creature.GetPowerAmount<DoubleEruptionPower>() : 0);
        if (repeats > 1)
        {
            tags.Add(Tag("REPEATS", repeats));
        }

        if (runGlobalHooks && owner.Creature.GetPowerAmount<FurnaceWallPower>() is > 0 and var wall)
        {
            tags.Add(Tag("BLOCK", wall));
        }

        if (furnace?.AppliesArmsToEruption == true)
        {
            if (PartInstaller.Docked(owner, PartSlot.Strike) is SpikeArmPart)
            {
                tags.Add(Tag("VULN", 1));
            }

            if (PartInstaller.Docked(owner, PartSlot.Defend) is ShieldArmPart)
            {
                tags.Add(Tag("BLOCK", ShieldArmPart.Bonus));
            }

            if (PartInstaller.Docked(owner, PartSlot.Defend) is SpeakerArmPart)
            {
                tags.Add(Tag("WEAK", 1));
            }
        }

        if (furnace != null)
        {
            if (furnace.HasDisc(BossDiscId.SoulFysh))
            {
                tags.Add(Tag("UNBLOCKABLE"));
            }

            if (!runGlobalHooks && furnace.HasDisc(BossDiscId.WaterfallGiant))
            {
                tags.Add(Tag("BLOCK_DMG"));
            }

            if (furnace.HasDisc(BossDiscId.CeremonialBeast))
            {
                tags.Add(Tag("STR_GAIN", 1));
            }

            if (furnace.HasDisc(BossDiscId.Vantom))
            {
                tags.Add(Tag("WEAK", 2));
            }

            if (furnace.HasDisc(BossDiscId.LagavulinMatriarch))
            {
                tags.Add(Tag("STR_DOWN", 2));
            }

            if (furnace.HasDisc(BossDiscId.TheKin))
            {
                tags.Add(Tag("BUDDY", 6));
            }

            if (furnace.HasDisc(BossDiscId.KnowledgeDemon))
            {
                tags.Add(Tag("DRAW", 2));
                tags.Add(Tag("ENERGY", 1));
            }

            if (furnace.HasDisc(BossDiscId.TheInsatiable))
            {
                tags.Add(Tag("KILL_HEAL", 4));
            }

            if (furnace.HasDisc(BossDiscId.EmperorCrab))
            {
                tags.Add(Tag("BLOCK", 6));
            }
        }

        StringValue = tags.Count == 0
            ? ""
            : "\n[blue](" + string.Join(" · ", tags) + ")[/blue]";
    }

    private static string Tag(string key, int? value = null)
    {
        string raw = LocString.GetIfExists("cards", $"SUPERAXEBOT-ERUPTION_EXTRA.{key}")?.GetRawText() ?? key;
        return value.HasValue ? raw.Replace("{0}", value.Value.ToString()) : raw;
    }
}
