using Content.Server.Anomaly;
using Content.Server.StationEvents.Components;
using Content.Shared.Anomaly.Components;
using Content.Shared.GameTicking.Components;
using Content.Shared.StationEvents.Events;
using Robust.Shared.Random;

namespace Content.Server.StationEvents.Events;

/// <summary> Forces specified anomaly behaviour on a number of anomalies found in game. </summary>
public sealed partial class AnomalyForceBehaviourRuleSystem : StationEventSystem<AnomalyForceBehaviourRuleComponent>
{
    [Dependency] private ServerAnomalySystem _anomaly = default!;
    [Dependency] private IRobustRandom _random = default!;

    /// <inheritdoc/>
    protected override void Started(Entity<AnomalyForceBehaviourRuleComponent, GameRuleComponent> ent, ref GameRuleStartedEvent args)
    {
        base.Started(ent, ref args);

        var behaviourToSet = ent.Comp1.BehaviourToSet;

        var anomalies = Station.GetEntitiesWithComponentOnStation<AnomalyComponent>(false);
        var remaining = ent.Comp1.AnomalyCount;
        while (remaining > 0 && anomalies.Count > 0)
        {
            var picked = _random.Pick(anomalies);
            if (picked.Comp.CurrentBehavior != behaviourToSet && !HasComp<AnomalySupercriticalComponent>(picked))
            {
                _anomaly.SetBehavior(picked, behaviourToSet);
                remaining--;
            }

            anomalies.Remove(picked);
        }
    }
}
