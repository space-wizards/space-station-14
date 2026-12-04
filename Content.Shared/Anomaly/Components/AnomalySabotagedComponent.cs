using Robust.Shared.GameStates;

namespace Content.Shared.Anomaly.Components;

/// <summary>
/// An attached bug destabilizes this anomaly on each pulse and falsifies its stability readouts.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class AnomalySabotagedComponent : Component
{
}
