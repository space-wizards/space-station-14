using Content.Server.StationEvents.Events;
using Content.Shared.Anomaly.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server.StationEvents.Components;

/// <summary>
/// Forces a number of anomalies found in game to specified anomaly behaviour.
/// </summary>
[RegisterComponent, Access(typeof(AnomalyForceBehaviourRuleSystem))]
public sealed partial class AnomalyForceBehaviourRuleComponent : Component
{
    /// <summary>
    /// Anomaly behaviour to be set on anomalies.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<AnomalyBehaviorPrototype> BehaviourToSetForExistingAnomalies;

    /// <summary>
    /// Anomaly behaviour to be set on anomalies.
    /// </summary>
    [DataField]
    public ProtoId<AnomalyBehaviorPrototype> BehaviourToSetForNewAnomalies;

    [DataField]
    public bool CreateNewAnomaliesIfMissing;

    /// <summary>
    /// Count of anomalies that should be affected.
    /// </summary>
    [DataField]
    public int AnomalyCount;
}
