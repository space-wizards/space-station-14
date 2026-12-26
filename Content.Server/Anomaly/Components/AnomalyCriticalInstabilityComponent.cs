using Content.Server.Anomaly.Effects;
using Content.Shared.Anomaly.Components;
using Content.Shared.Radio;
using Robust.Shared.Prototypes;

namespace Content.Server.Anomaly.Components;

/// <summary>
/// Marker for anomaly to go into state of critical instability - explodes on next pulse.
/// Also provides announcement (from anomaly generator) and sets next pulse time.
/// </summary>
[RegisterComponent]
[Access(typeof(AnomalyCriticalInstabilitySystem))]
public sealed partial class AnomalyCriticalInstabilityComponent : Component
{
    /// <summary>
    /// Amount of stability change on component init. <seealso cref="AnomalyComponent.Stability"/>
    /// </summary>
    [DataField]
    public float StabilityChangeOnInit = 1f;

    /// <summary>
    /// Timer to be set for next pulse. Will get some variations applied from <see cref="AnomalyComponent.PulseVariation"/>.
    /// </summary>
    [DataField]
    public TimeSpan SetNextPulseTo = TimeSpan.FromMinutes(2);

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

    /// <summary>
    /// How many hits needed to get transformation chance to 100%.
    /// Each hit with transformation particle while having
    /// this component would increase probability of successful behaviour change.
    /// </summary>
    [DataField]
    public int HitsRequiredToGuaranteedTransformation = 3;

    /// <summary>
    /// Current amount of hits this anomaly received by particles with transformation effect.
    /// </summary>
    [DataField]
    public int CurrentTransformationHits;
}
