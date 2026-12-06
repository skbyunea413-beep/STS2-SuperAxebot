using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Rooms;

namespace SuperAxebot.SuperAxebotCode.Discs;

/// <summary>
/// Act 1 and Act 2 Boss Discs unlocked by the Superheated Furnace when defeating a boss.
/// Each disc grants a combat passive and empowers Great Eruption.
/// </summary>
public enum BossDiscId
{
    Vantom,
    WaterfallGiant,
    TheKin,
    CeremonialBeast,
    LagavulinMatriarch,
    SoulFysh,
    EmperorCrab,
    KnowledgeDemon,
    TheInsatiable
}

public static class BossDiscCatalog
{
    public static readonly IReadOnlyList<BossDiscId> All = Enum.GetValues<BossDiscId>();

    /// <summary>Identifies which Boss Disc corresponds to a defeated boss combat room.</summary>
    public static BossDiscId? MatchFromCombat(CombatRoom room)
    {
        List<string> keys = [room.Encounter.Id.Entry.ToUpperInvariant()];
        foreach (Creature enemy in room.CombatState.Enemies)
        {
            if (enemy.Monster != null)
            {
                keys.Add(enemy.Monster.Id.Entry.ToUpperInvariant());
            }
        }

        foreach (string key in keys)
        {
            if (key.Contains("VANTOM")) return BossDiscId.Vantom;
            if (key.Contains("WATERFALL")) return BossDiscId.WaterfallGiant;
            if (key.Contains("KIN_PRIEST") || key.Contains("KIN_FOLLOWER") || key.Contains("THE_KIN")) return BossDiscId.TheKin;
            if (key.Contains("CEREMONIAL")) return BossDiscId.CeremonialBeast;
            if (key.Contains("LAGAVULIN")) return BossDiscId.LagavulinMatriarch;
            if (key.Contains("SOUL_FYSH")) return BossDiscId.SoulFysh;
            if (key.Contains("CRUSHER") || key.Contains("ROCKET") || key.Contains("CRAB")) return BossDiscId.EmperorCrab;
            if (key.Contains("KNOWLEDGE")) return BossDiscId.KnowledgeDemon;
            if (key.Contains("INSATIABLE")) return BossDiscId.TheInsatiable;
        }

        return null;
    }

    public static bool TryParse(string value, out BossDiscId disc) => Enum.TryParse(value, ignoreCase: true, out disc);
}
