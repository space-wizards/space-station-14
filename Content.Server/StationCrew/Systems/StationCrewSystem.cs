using Content.Server.RoundEnd;
using Content.Shared.CCVar;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.StationCrew.Components;
using Content.Shared.StatusIcon.Components;
using Robust.Shared.Configuration;

namespace Content.Server.StationCrew.Systems;

/// <summary>
/// This system can handle anything in regard to station crew.
/// For example, it handles automatically calling the shuttle if too many crew members perished.
/// </summary>
public sealed partial class StationCrewSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private RoundEndSystem _roundEnd = default!;

    /// <summary>
    /// This is the percentage of dead crew that would cause a shuttle call.
    /// </summary>
    private float _massCasualtyPercentageShuttleCall;


    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_config, CCVars.EmergencyShuttleAutoCallMassCasualty, OnCFGValueChanged, true);
    }

    private void OnCFGValueChanged(float value)
    {
        _massCasualtyPercentageShuttleCall = value;
    }

    /// <summary>
    /// This checks for mass casualty of crew and automatically calls an un-recallable shuttle.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnMobStateChanged(Entity<StationCrewComponent> crew, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead)
            return;

        TryCallMassCasualty();
    }

    /// <summary>
    /// Check whether enough station crew have died to automatically call the shuttle and do so.
    /// </summary>
    private void TryCallMassCasualty()
    {
        var totalCounter = 0;
        var deadCounter = 0;

        var query = EntityQueryEnumerator<JobStatusComponent, MobStateComponent>();
        while (query.MoveNext(out var jobStatus, out var mobState))
        {
            if (!jobStatus.IsCrew)
                continue;

            totalCounter++;

            if (mobState.CurrentState == MobState.Dead)
                deadCounter++;
        }
        // Never, and I mean, NEVER divide by zero or you'll doom us all!
        if (totalCounter == 0 || (float) deadCounter / totalCounter < _massCasualtyPercentageShuttleCall)
            return;

        var announcement = "round-end-system-mass-casualty-announcement";
        var announcer = "round-end-system-mass-casualty-sender-announcement";
        _roundEnd.RequestRoundEnd(null, null, false, announcement, announcer, true);
    }
}
