using Robust.Shared.GameStates;

namespace Content.Shared.Anomaly.Components;

/// <summary>
/// A single-use bug that can be attached to an anomaly.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class AnomalySabotageComponent : Component
{
    [DataField]
    public TimeSpan AttachDelay = TimeSpan.FromSeconds(2);
}
