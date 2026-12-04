using Robust.Shared.GameStates;

namespace Content.Shared.Anomaly.Components;

/// <summary>
/// An attached bug destabilizes this anomaly on each pulse and falsifies its stability readouts.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class AnomalySabotagedComponent : Component
{
    /// <summary>
    /// Whether a bug has been scanned or not.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Revealed;
}
