using Content.Server.Anomaly;
using Content.Server.StationEvents.Components;
using Content.Shared.GameTicking.Components;
using Content.Shared.Station.Components;
using Content.Shared.StationEvents.Components;
using Content.Shared.StationEvents.Events;
using Robust.Shared.Prototypes;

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
        if (!TryComp<StationEventComponent>(ent, out var stationEvent))
            return;

        var str = Loc.GetString("anomaly-spawn-event-announcement",
            ("sighting", Loc.GetString($"anomaly-spawn-sighting-{RobustRandom.Next(1, 6)}")));
        stationEvent.StartAnnouncement = str;

        base.Added(ent, ref args);
    }

    protected override void Started(Entity<AnomalySpawnRuleComponent, GameRuleComponent> ent, ref GameRuleStartedEvent args)
    {
        base.Started(ent, ref args);

        var spawnRule = ent.Comp1;
        var amountToSpawn = spawnRule.AmountToSpawn.Next(RobustRandom);
        SpawnRandomAnomalies(amountToSpawn, spawnRule.AnomalySpawnerPrototype);
    }

    /// <summary>
    /// Tries to spawn provided amount of prototypes on a random tiles of station maps biggest chunk available.
    /// </summary>
    public IReadOnlyList<EntityUid> SpawnRandomAnomalies(int amountToSpawn, EntProtoId prototype)
    {
        if (!Station.TryGetRandomStation<StationEventEligibleComponent>(out var chosenStation))
            return [];

        if (!TryComp<StationDataComponent>(chosenStation, out var stationData))
            return [];

        var grid = Station.GetLargestGrid((chosenStation.Value, stationData));

        if (grid is null)
            return [];

        var list = new List<EntityUid>();
        for (var i = 0; i < amountToSpawn; i++)
        {
            var result = _anomaly.SpawnOnRandomGridLocation(grid.Value, prototype); // TODO: need to spawn not entity by proto, use EntityTable stuff!
            if (result.HasValue)
                list.Add(result.Value);
        }

        return list;
    }
}
