using Content.Server.Administration.Logs;
using Content.Server.RoundEnd;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Roles;
using Content.Shared.StationCrew.Components;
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
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedRoleSystem _role = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;

    /// <summary>
    /// This is the percentage of dead crew that would cause a shuttle call.
    /// </summary>
    private float _massCasualtyPercentageShuttleCall;

    private TimeSpan _emergencyCallEnabledAfter;
    private bool _isEmergencyCallDueToDeathTallEnabled;
    private IDisposable? _configSubscriptions;

    public override void Initialize()
    {
        base.Initialize();

        _configSubscriptions = _config.SubscribeMultiple()
               .OnValueChanged(CCVars.EmergencyShuttleAutoCallDueToCrewDeadEnabled, value => _isEmergencyCallDueToDeathTallEnabled = value, true)
               .OnValueChanged(CCVars.EmergencyShuttleAutoCallDueToCrewDeadUnlockTime, value => _emergencyCallEnabledAfter = TimeSpan.FromMinutes(value), true)
               .OnValueChanged(CCVars.EmergencyShuttleAutoCallDueToCrewDeadThreshold, value => _massCasualtyPercentageShuttleCall = value, true);
    }

    /// <summary> When player detaches from body for some reason - try to check conditions for evac. </summary>
    [SubscribeLocalEvent]
    private void OnPlayerDetached(Entity<MindContainerComponent> crew, ref MindGotRemovedEvent args)
    {
        if (crew.Comp.LastMind == null || !_role.MindHasRole<StationCrewMindRoleComponent>(crew.Comp.LastMind.Value, out _))
            return;

        TryCallDueToMassCasualty();
    }

    /// <summary>
    /// This checks for mass casualty of crew and automatically calls an un-recallable shuttle.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnMobStateChanged(Entity<MindContainerComponent> crew, ref MobStateChangedEvent args)
    {
        // TODO: add delay for check, so round would not end with one specific death but with some delay after that
        if (args.NewMobState != MobState.Dead || crew.Comp.LastMind == null)
            return;

        if (!_role.MindHasRole<StationCrewMindRoleComponent>(crew.Comp.LastMind.Value, out _))
            return;

        TryCallDueToMassCasualty();
    }

    /// <summary>
    /// Check whether enough station crew have died to automatically call the shuttle and do so.
    /// </summary>
    private void TryCallDueToMassCasualty()
    {
        if (!_isEmergencyCallDueToDeathTallEnabled || _ticker.GetRoundTime() < _emergencyCallEnabledAfter)
            return;

        var countAlive = 0;
        var countTotal = 0;
        var query = EntityQueryEnumerator<StationCrewMindRoleComponent, MindComponent>();
        while (query.MoveNext(out _, out var mindComponent))
        {
            countTotal++;
            if (mindComponent.CurrentEntity is not { } crewMemberEntity)
                continue;

            if(_mobState.IsAlive(crewMemberEntity))
                countAlive++;
        }

        var activeCount = countAlive;

        float inactiveCount = countTotal - activeCount;
        var deadPercent = inactiveCount / countTotal;
        if (countTotal == 0 || deadPercent < _massCasualtyPercentageShuttleCall)
            return;

        const string announcement = "round-end-system-mass-casualty-announcement";
        const string announcer = "round-end-system-mass-casualty-sender-announcement";
        _roundEnd.RequestRoundEnd(null, null, false, announcement, announcer, true);
        _adminLogger.Add(
            LogType.ShuttleCalled,
            LogImpact.High,
            $"Shuttle automatically called due to {deadPercent}% ( {countTotal - countAlive} / {countTotal} ) of crew being dead."
        );
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _configSubscriptions?.Dispose();
    }
}
