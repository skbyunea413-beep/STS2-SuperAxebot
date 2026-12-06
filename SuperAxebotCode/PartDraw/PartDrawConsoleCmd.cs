using MegaCrit.Sts2.Core.DevConsole;
using MegaCrit.Sts2.Core.DevConsole.ConsoleCommands;
using MegaCrit.Sts2.Core.Entities.Players;
using SuperAxebot.SuperAxebotCode.Parts;

namespace SuperAxebot.SuperAxebotCode.PartDraw;

/// <summary>"axebot_partdraw" in the game's console: plays the show a new arm is come by with, without an
/// arm having to be found for it. Nothing is given: it is only the show. "axebot_partdraw rare" (or common,
/// uncommon) plays it for some arm of that rarity; "axebot_partdraw clam" for the arm whose name has that in
/// it; with nothing said, for any arm.</summary>
public sealed class PartDrawConsoleCmd : AbstractConsoleCmd
{
    public override string CmdName => "axebot_partdraw";

    public override string Args => "[common|uncommon|rare|part of an arm's name]";

    public override string Description => "Plays the Axebot's part draw show. Nothing is given.";

    public override bool IsNetworked => false;

    public override bool DebugOnly => false;

    public override CmdResult Process(Player? issuingPlayer, string[] args)
    {
        List<AxebotPart> arms = PartInstaller.AllParts.ToList();
        if (args.Length > 0)
        {
            arms = Enum.TryParse(args[0], true, out PartRarity rarity)
                ? arms.Where(arm => arm.Rarity == rarity).ToList()
                : arms.Where(arm => arm.Id.Entry.Contains(args[0], StringComparison.OrdinalIgnoreCase)).ToList();
        }

        if (arms.Count == 0)
        {
            return new CmdResult(false, $"No arm is called {args[0]}.");
        }

        AxebotPart shown = arms[Random.Shared.Next(arms.Count)];
        PartDrawFlow.Show(shown);
        return new CmdResult(true, $"Playing the part draw show for {shown.Id.Entry}.");
    }
}
