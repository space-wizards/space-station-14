using Robust.Shared.GameStates;

namespace Content.Shared.Anomaly.Components;

/// <summary>
/// A single-use bug that can be attached to an anomaly.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class AnomalySabotageComponent : Component
{
    /// <summary>
    /// The time to attach it.
    /// </summary>
    [DataField]
    public TimeSpan AttachDelay = TimeSpan.FromSeconds(2);

    /// <summary>
    /// The instability applied each pulse.
    /// </summary>
    [DataField]
    public float InstabilityPerPulse = 0.2f;
}
