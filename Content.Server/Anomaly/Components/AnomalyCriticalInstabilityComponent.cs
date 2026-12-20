using Content.Server.Anomaly.Effects;
using Content.Shared.Anomaly.Components;
using Content.Shared.Radio;
using Robust.Shared.Prototypes;

namespace Content.Server.Anomaly.Components;

/// <summary>
/// Marker for anomaly to go into state of critical instability - explodes on next pulse.
/// Also provides announcement (from anomaly generator) and sets next pulse time.
/// </summary>
[RegisterComponent, Access(typeof(AnomalyCriticalInstabilitySystem))]
public sealed partial class AnomalyCriticalInstabilityComponent : Component
{
    /// <summary>
    /// Amount of stability change on component init. <seealso cref="AnomalyComponent.Stability"/>
    /// </summary>
    [DataField]
    public float StabilityChangeOnInit = 1f;

    /// <summary>
    /// Do we allow stabilization of anomaly using particles?
    /// </summary>
    [DataField]
    public bool AllowStabilizationParticles = true;

    /// <summary>
    /// Timer to be set for next pulse. Will get some variations applied from <see cref="AnomalyComponent.PulseVariation"/>.
    /// </summary>
    [DataField]
    public int SetNextPulseTo = 120;

    /// <summary>
    /// Channel to send announcement (<see cref="AnnouncementText"/>) to.
    /// </summary>
    [DataField]
    public ProtoId<RadioChannelPrototype>? AnnouncementChannel = "Science";

    /// <summary>
    /// Text for announcement of anomaly going into instability state.
    /// Includes name of location for anomaly under 'location' label.
    /// If null, or if <see cref="AnnouncementChannel"/> is null, no announcement will be sent.
    /// </summary>
    [DataField]
    public LocId? AnnouncementText;
}
