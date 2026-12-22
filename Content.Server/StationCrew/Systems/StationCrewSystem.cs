using Content.Server.RoundEnd;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Roles;
using Content.Shared.StationCrew.Components;
using Robust.Shared.Configuration;
using Robust.Shared.Player;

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

    private int _totalCount;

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

    /// <summary> Resets dead counter and total counter. </summary>
    [SubscribeLocalEvent]
    private void OnRoundRestart(GameRunLevelChangedEvent args)
    {
        if (args.New == GameRunLevel.InRound)
            _totalCount = 0;
    }

    /// <summary> When player detaches from body for some reason - try to check conditions for evac. </summary>
    [SubscribeLocalEvent]
    private void OnPlayerDetached(Entity<MindContainerComponent> crew, ref PlayerDetachedEvent args)
    {
        if (crew.Comp.LastMind == null || !_role.MindHasRole<StationCrewMindRoleComponent>(crew.Comp.LastMind.Value, out _))
            return;

        TryCallDueToMassCasualty();
    }

    /// <summary> Adds to total counter each time entity with component is initialized. </summary>
    [SubscribeLocalEvent]
    private void OnInit(Entity<StationCrewMindRoleComponent> ent, ref MapInitEvent args)
    {
        _totalCount++;
    }

    /// <summary>
    /// This checks for mass casualty of crew and automatically calls an un-recallable shuttle.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnMobStateChanged(Entity<MindContainerComponent> crew, ref MobStateChangedEvent args)
    {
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

        var activeCount = CountAliveCrew();

        float inactiveCount = _totalCount - activeCount;
        if (_totalCount == 0 || inactiveCount / _totalCount < _massCasualtyPercentageShuttleCall)
            return;

        const string announcement = "round-end-system-mass-casualty-announcement";
        const string announcer = "round-end-system-mass-casualty-sender-announcement";
        _roundEnd.RequestRoundEnd(null, null, false, announcement, announcer, true);
    }

    private int CountAliveCrew()
    {
        var count = 0;
        var query = EntityQueryEnumerator<StationCrewMindRoleComponent, MindComponent>();
        while (query.MoveNext(out _, out var mindComponent))
        {
            if (mindComponent.CurrentEntity is not { } crewMemberEntity)
                continue;

            if(_mobState.IsAlive(crewMemberEntity))
                count++;
        }

        return count;
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _configSubscriptions?.Dispose();
    }
}
