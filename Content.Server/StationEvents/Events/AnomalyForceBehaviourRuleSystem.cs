using System.Linq;
using Content.Server.Anomaly;
using Content.Server.StationEvents.Components;
using Content.Shared.Anomaly.Components;
using Content.Shared.GameTicking.Components;
using Content.Shared.StationEvents.Events;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.StationEvents.Events;

/// <summary> Forces specified anomaly behaviour on a number of anomalies found in game. </summary>
public sealed partial class AnomalyForceBehaviourRuleSystem : StationEventSystem<AnomalyForceBehaviourRuleComponent>
{
    private static readonly EntProtoId SpawnerPrototype = "RandomAnomalyWithoutInjectorSpawner";

    [Dependency] private ServerAnomalySystem _anomaly = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private AnomalySpawnRule _anomalySpawnRule = default!;

    [Dependency] private EntityQuery<AnomalyComponent> _anomalyQuery;

    /// <inheritdoc/>
    protected override void Started(Entity<AnomalyForceBehaviourRuleComponent, GameRuleComponent> ent, ref GameRuleStartedEvent args)
    {
        base.Started(ent, ref args);


        var anomalies = Station.GetEntitiesWithComponentOnStation<AnomalyComponent>(false);
        var needToPick = ent.Comp1.AnomalyCount;

        IReadOnlyList<EntityUid> newAnomalies = [];
        if (anomalies.Count < needToPick)
        {
            newAnomalies = _anomalySpawnRule.SpawnRandomAnomalies(needToPick - anomalies.Count, SpawnerPrototype);

            foreach (var newAnomaly in newAnomalies)
            {
                if (_anomalyQuery.TryComp(newAnomaly, out var anomalyComp))
                {
                    anomalies.Add((newAnomaly, anomalyComp));
                }
            }
        }

        while (needToPick > 0 && anomalies.Count > 0)
        {
            var picked = _random.Pick(anomalies);

            var behaviourToSet = newAnomalies.Contains(picked)
                ? ent.Comp1.BehaviourToSetForNewAnomalies
                : ent.Comp1.BehaviourToSetForExistingAnomalies;

            if (picked.Comp.CurrentBehavior != behaviourToSet)
            {
                _anomaly.SetBehavior(picked, behaviourToSet);
                needToPick--;
            }

            anomalies.Remove(picked);
        }
    }
}
