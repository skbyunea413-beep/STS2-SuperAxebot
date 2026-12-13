using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Runs;
using SuperAxebot.SuperAxebotCode.Workshop;

namespace SuperAxebot.SuperAxebotCode.Events;

/// <summary>One sealed costume per visit. Like the other cosmetics this is local and solo-only.</summary>
public sealed class AbandonedDollShop : SuperAxebotEvent
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new StringVar("SkinName")];

    public override bool IsAllowed(IRunState runState) =>
        base.IsAllowed(runState) && SkinStore.Remaining.Length > 0;

    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
    [
        new EventOption(this, Open, ModOptionKey("OPEN")),
        new EventOption(this, Leave, ModOptionKey("LEAVE"))
    ];

    private Task Open()
    {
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
