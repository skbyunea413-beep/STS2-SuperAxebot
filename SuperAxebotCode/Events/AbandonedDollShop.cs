using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Runs;
using SuperAxebot.SuperAxebotCode.Workshop;

namespace SuperAxebot.SuperAxebotCode.Events;

/// <summary>One sealed costume per visit, saved only on the choosing player’s machine.</summary>
public sealed class AbandonedDollShop : SuperAxebotEvent
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new StringVar("SkinName")];

    // The event pool must agree across peers, including those with a complete wardrobe.
    public override bool IsAllowed(IRunState runState) =>
        base.IsAllowed(runState) && (runState.Players.Count > 1 || SkinStore.Remaining.Length > 0);

    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
    [
        new EventOption(this, Owner != null && AxebotParty.IsLocal(Owner) && SkinStore.Remaining.Length == 0
            ? null : Open, ModOptionKey("OPEN")),
        new EventOption(this, Leave, ModOptionKey("LEAVE"))
    ];

    private Task Open()
    {
        if (Owner == null || !AxebotParty.IsLocal(Owner)) return Leave();
        string[] available = SkinStore.Remaining;
        if (available.Length == 0) return Leave();
        string id = available[Rng.NextInt(available.Length)];
        SkinStore.UnlockAndWear(id);
        ((StringVar)DynamicVars["SkinName"]).StringValue = SkinStore.Name(id);
        SetEventFinished(PageDescription("OPEN"));
        return Task.CompletedTask;
    }

    private Task Leave()
    {
        SetEventFinished(PageDescription("LEAVE"));
        return Task.CompletedTask;
    }
}
