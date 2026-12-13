using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Runs;
using SuperAxebot.SuperAxebotCode.Character;
using SuperAxebot.SuperAxebotCode.Relics;

namespace SuperAxebot.SuperAxebotCode;

internal static class AxebotParty
{
    // Preserve the solo furnace fallback. A borrowed relic never qualifies a mixed party.
    internal static bool Allows(IRunState run) =>
        run.Players.Count > 0 && run.Players.All(player => player.Character is AxebotCharacter)
        || run.Players.Count == 1 && run.Players[0].Relics.OfType<SuperheatedFurnace>().Any();

    // The game executes each player's event and rest-site actions on every peer.
    internal static bool IsLocal(Player player) => player.RunState.Players.Count == 1 || LocalContext.IsMe(player);
}
