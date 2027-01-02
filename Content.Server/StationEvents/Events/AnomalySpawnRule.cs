using Content.Server.Anomaly;
using Content.Server.StationEvents.Components;
using Content.Shared.GameTicking.Components;
using Content.Shared.Station.Components;
using Content.Shared.StationEvents.Components;
using Content.Shared.StationEvents.Events;

namespace Content.Server.StationEvents.Events;

/// <summary>
/// Handler for events spawning an anomaly on station.
/// </summary>
/// <seealso cref="AnomalySpawnRuleComponent"/>
public sealed partial class AnomalySpawnRule : StationEventSystem<AnomalySpawnRuleComponent>
{
    [Dependency] private ServerAnomalySystem _anomaly = default!;

    protected override void Added(Entity<AnomalySpawnRuleComponent, GameRuleComponent> ent, ref GameRuleAddedEvent args)
    {
        if (!HasComp<StationEventComponent>(ent))
            return;

        FormatAnomalySpawnAnnouncement(ent.Owner);

        base.Added(ent, ref args);
    }

    public void FormatAnomalySpawnAnnouncement(Entity<StationEventComponent?> stationEvent)
    {
        if (!Resolve(stationEvent, ref stationEvent.Comp)
            || stationEvent.Comp.StartAnnouncement is not { } announcement)
            return;

        stationEvent.Comp.StartAnnouncement = Loc.GetString(announcement,
            ("sighting", Loc.GetString($"anomaly-spawn-sighting-{RobustRandom.Next(1, 6)}")));
    }

    protected override void Started(Entity<AnomalySpawnRuleComponent, GameRuleComponent> ent, ref GameRuleStartedEvent args)
    {
        base.Started(ent, ref args);

        if (!Station.TryGetRandomStation<StationEventEligibleComponent>(out var chosenStation))
            return;

        if (!TryComp<StationDataComponent>(chosenStation, out var stationData))
            return;

        var grid = Station.GetLargestGrid((chosenStation.Value, stationData));

        if (grid is null)
            return;

        var amountToSpawn = ent.Comp1.AmountToSpawn.Next(RobustRandom);
        for (var i = 0; i < amountToSpawn; i++)
        {
            _anomaly.SpawnOnRandomGridLocation(grid.Value, ent.Comp1.AnomalySpawnerPrototype);
        }
    }
}
