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
using Content.Shared.Roles.Components;
using Content.Shared.StationCrew.Components;
using Robust.Shared.Configuration;
using Robust.Shared.Containers;

namespace Content.Server.StationCrew.Systems;

/// <summary>
/// This system can handle anything in regard to station crew.
/// For example, it handles automatically calling the shuttle if too many crew members perished.
/// </summary>
public sealed partial class StationCrewSystem : EntitySystem
{
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private RoundEndSystem _roundEnd = default!;
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedRoleSystem _role = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;

    /// <summary>
    /// This is the percentage of dead crew that would cause a shuttle call.
    /// </summary>
    private float _massCasualtyPercentageShuttleCall;

    private TimeSpan _emergencyCallEnabledAfter;
    private TimeSpan _emergencyCallDueToCrewDeadTime;
    private bool _isEmergencyCallDueToDeathTallEnabled;
    private IDisposable? _configSubscriptions;

    public override void Initialize()
    {
        base.Initialize();

        _configSubscriptions = _config.SubscribeMultiple()
               .OnValueChanged(CCVars.EmergencyShuttleAutoCallDueToCrewDeadEnabled, value => _isEmergencyCallDueToDeathTallEnabled = value, true)
               .OnValueChanged(CCVars.EmergencyShuttleAutoCallDueToCrewDeadUnlockTime, value => _emergencyCallEnabledAfter = TimeSpan.FromMinutes(value), true)
               .OnValueChanged(CCVars.EmergencyShuttleAutoCallDueToCrewDeadThreshold, value => _massCasualtyPercentageShuttleCall = value, true)
               .OnValueChanged(CCVars.EmergencyShuttleAutoCallDueToCrewDeadTime, value => _emergencyCallDueToCrewDeadTime = TimeSpan.FromMinutes(value), true);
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
        var query = EntityQueryEnumerator<StationCrewMindRoleComponent, MindRoleComponent>();
        while (query.MoveNext(out var uid, out _, out _))
        {
            // We query mindroles, which are contained in a container on the mind.
            // So we grab the container of the mindrole and check if its a mind.
            if (!_container.TryGetContainingContainer(uid, out var container) || !TryComp<MindComponent>(container.Owner, out var mindComponent))
                continue;

            countTotal++;

            if (!_mind.IsCharacterDeadIc(mindComponent))
                countAlive++;
        }

        var activeCount = countAlive;

        float inactiveCount = countTotal - activeCount;
        var deadPercent = inactiveCount / countTotal;
        if (countTotal == 0 || deadPercent < _massCasualtyPercentageShuttleCall)
            return;

        _roundEnd.RequestRoundEnd(_emergencyCallDueToCrewDeadTime, null, null, false, "round-end-system-mass-casualty-announcement", "round-end-system-mass-casualty-sender-announcement", true);
        _adminLogger.Add(
            LogType.ShuttleCalled,
            LogImpact.High,
            $"Shuttle automatically called due to {deadPercent * 100}% ( {countTotal - countAlive} / {countTotal} ) of crew being dead."
        );
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _configSubscriptions?.Dispose();
    }
}
