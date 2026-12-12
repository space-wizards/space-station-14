using Robust.Shared.GameStates;

namespace Content.Shared.Anomaly.Components;

/// <summary>
/// An attached bug destabilizes this anomaly on each pulse and falsifies its stability readouts.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class AnomalySabotagedComponent : Component
{
    /// <summary>
    /// The additional instability on each pulse.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float InstabilityPerPulse = 0.2f;

    /// <summary>
    /// Whether a bug has been scanned or not.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Revealed;
}
