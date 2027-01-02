using Content.Server.StationEvents.Components;
using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;
using Content.Shared.GameTicking.Components;
using Content.Shared.Lock;
using Content.Shared.Station.Components;
using Content.Shared.StationEvents.Components;
using Content.Shared.StationEvents.Events;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.StationEvents.Events;

/// <summary>
/// This event will open and bolt airlocks and unlock lockers with access from randomly selected access groups.
/// </summary>
/// <seealso cref="GreytideVirusRuleComponent"/>
public sealed partial class GreytideVirusRule : StationEventSystem<GreytideVirusRuleComponent>
{
    [Dependency] private AccessReaderSystem _access = default!;
    [Dependency] private SharedDoorSystem _door = default!;
    [Dependency] private LockSystem _lock = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private IRobustRandom _random = default!;

    [Dependency] private EntityQuery<FirelockComponent> _firelockQuery = default!;
    [Dependency] private EntityQuery<AccessReaderComponent> _accessReaderQuery = default!;

    protected override void Added(Entity<GreytideVirusRuleComponent, GameRuleComponent> ent, ref GameRuleAddedEvent args)
    {
        if (!HasComp<StationEventComponent>(ent))
            return;

        var virusComp = ent.Comp1;

        // pick severity randomly from range if not specified otherwise
        virusComp.Severity ??= virusComp.SeverityRange.Next(_random);
        virusComp.Severity = Math.Min(virusComp.Severity.Value, virusComp.AccessGroups.Count);

        FormatVirusAnnouncement(ent.Owner, virusComp);

        base.Added(ent, ref args);
    }

    public void FormatVirusAnnouncement(Entity<StationEventComponent?> stationEvent,
        GreytideVirusRuleComponent virusComp)
    {
        if (!Resolve(stationEvent, ref stationEvent.Comp)
            || stationEvent.Comp.StartAnnouncement is not { } announcement)
            return;

        var severity = virusComp.Severity ?? virusComp.SeverityRange.Next(_random);
        stationEvent.Comp.StartAnnouncement = Loc.GetString(announcement, ("severity", severity));
    }
    protected override void Started(Entity<GreytideVirusRuleComponent, GameRuleComponent> ent, ref GameRuleStartedEvent args)
    {
        base.Started(ent, ref args);

        var virusComp = ent.Comp1;

        if (virusComp.Severity == null)
            return;

        if (!Station.TryGetRandomStation<StationEventEligibleComponent>(out var chosenStation))
            return;

        // pick random access groups
        var chosen = _random.GetItems(virusComp.AccessGroups, virusComp.Severity.Value, allowDuplicates: false);

        // combine all the selected access groups
        var accessIds = new HashSet<ProtoId<AccessLevelPrototype>>();
        foreach (var group in chosen)
        {
            if (_prototype.Resolve(group, out var proto))
                accessIds.UnionWith(proto.Tags);
        }

        var lockQuery = AllEntityQuery<LockComponent, TransformComponent>();
        while (lockQuery.MoveNext(out var lockUid, out var lockComp, out var xform))
        {
            if (!_accessReaderQuery.TryComp(lockUid, out var accessComp))
                continue;

            // make sure not to hit CentCom or other maps
            if (CompOrNull<StationMemberComponent>(xform.GridUid)?.Station != chosenStation.Value.Owner)
                continue;

            // check access
            // the AreAccessTagsAllowed function is a little weird because it technically has support for certain tags to be locked out of opening something
            // which might have unintened side effects (see the comments in the function itself)
            // but no one uses that yet, so it is fine for now
            if (!_access.AreAccessTagsAllowed(accessIds, accessComp) || _access.AreAccessTagsAllowed(virusComp.Blacklist, accessComp))
                continue;

            // open lockers
            _lock.Unlock(lockUid, null, lockComp);
        }

        var airlockQuery = AllEntityQuery<AirlockComponent, DoorComponent, TransformComponent>();
        while (airlockQuery.MoveNext(out var airlockUid, out var airlockComp, out var doorComp, out var xform))
        {
            // don't space everything
            if (_firelockQuery.HasComp(airlockUid))
                continue;

            // make sure not to hit CentCom or other maps
            if (CompOrNull<StationMemberComponent>(xform.GridUid)?.Station != chosenStation.Value.Owner)
                continue;

            // use the access reader from the door electronics if they exist
            if (!_access.GetMainAccessReader(airlockUid, out var accessEnt))
                continue;

            // check access
            if (!_access.AreAccessTagsAllowed(accessIds, accessEnt.Value.Comp) || _access.AreAccessTagsAllowed(virusComp.Blacklist, accessEnt.Value.Comp))
                continue;

            // open and bolt airlocks
            _door.TryOpenAndBolt(airlockUid, doorComp, airlockComp);
        }
    }
}
