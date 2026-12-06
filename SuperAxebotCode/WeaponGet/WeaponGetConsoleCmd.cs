using MegaCrit.Sts2.Core.DevConsole;
using MegaCrit.Sts2.Core.DevConsole.ConsoleCommands;
using MegaCrit.Sts2.Core.Entities.Players;
using SuperAxebot.SuperAxebotCode.Discs;

namespace SuperAxebot.SuperAxebotCode.WeaponGet;

/// <summary>"axebot_weaponget" in the game's console: plays a "weapon get" show without a boss having to be
/// beaten for it. Nothing is given: it is only the show. "axebot_weaponget SoulFysh" plays that disc's;
/// "axebot_weaponget SoulFysh Vantom TheKin" plays it as if those two were in the furnace already.</summary>
public sealed class WeaponGetConsoleCmd : AbstractConsoleCmd
{
    public override string CmdName => "axebot_weaponget";

    public override string Args => "[disc] [discs already owned...]";

    public override string Description =>
        "Plays the Axebot's weapon get show: " + string.Join(", ", BossDiscCatalog.All) + " (Vantom if none is named).";

    public override bool IsNetworked => false;

    public override bool DebugOnly => false;

    public override CmdResult Process(Player? issuingPlayer, string[] args)
    {
        BossDiscId disc = BossDiscId.Vantom;
        if (args.Length > 0 && !BossDiscCatalog.TryParse(args[0], out disc))
        {
            return new CmdResult(false, $"No disc is called {args[0]}. There are: {string.Join(", ", BossDiscCatalog.All)}.");
        }

        List<BossDiscId> owned = [];
        foreach (string name in args.Skip(1))
        {
            if (BossDiscCatalog.TryParse(name, out BossDiscId had))
            {
                owned.Add(had);
            }
        }

        _ = WeaponGetFlow.Play(disc, owned);
        return new CmdResult(true, $"Playing the weapon get show for {disc}.");
    }
}
