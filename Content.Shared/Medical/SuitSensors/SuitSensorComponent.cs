using Content.Shared.DeviceNetwork;
using Content.Shared.Trigger.Systems;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.Medical.SuitSensors;

/// <summary>
/// Tracking device, embedded in almost all uniforms and jumpsuits.
/// If enabled, will report to crew monitoring console owners position and status.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(SharedSuitSensorSystem))]
[AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class SuitSensorComponent : Component
{
    /// <summary>
    /// If true, the user of this sensor is always itself, and is always active regardless of container.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool SelfUser;

    /// <summary>
    /// Hack to know if the suit sensor should transmit coords.
    /// </summary>
    /// <remarks>
    /// Normally the system uses <see cref="User"/> is null for this, but I can't do that with <see cref="SelfUser"/>.
    /// </remarks>
    [DataField, AutoNetworkedField]
    [Access(typeof(EmergencyBeaconOnTriggerSystem))]
    public bool Active;

    /// <summary>
    /// Choose a random sensor mode when item is spawned.
    /// </summary>
    [DataField]
    public bool RandomMode = true;

    /// <summary>
    /// If true user can't change suit sensor mode
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool ControlsLocked;

    /// <summary>
    /// How much time it takes to change another player's sensors
    /// </summary>
    [DataField]
    public float SensorsTime = 1.75f;

    /// <summary>
    /// Current sensor mode. Can be switched by user verbs.
    /// </summary>
    [DataField, AutoNetworkedField]
    public SuitSensorMode Mode = SuitSensorMode.SensorOff;

    /// <summary>
    /// Activate sensor if user wear it in this slot.
    /// </summary>
    [DataField]
    public string ActivationSlot = "jumpsuit";

    /// <summary>
    /// Activate sensor if user has this in a sensor-compatible container.
    /// </summary>
    [DataField]
    public string? ActivationContainer;

    /// <summary>
    /// How often does sensor update its owners status (in seconds). Limited by the system update rate.
    /// </summary>
    [DataField]
    public TimeSpan UpdateRate = TimeSpan.FromSeconds(2f);

    /// <summary>
    /// Current user that wears suit sensor. Null if nobody wearing it.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? User;

    /// <summary>
    /// Next time when sensor updated owners status
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer))]
    [AutoPausedField]
    public TimeSpan NextUpdate = TimeSpan.Zero;

    /// <summary>
    /// The station this suit sensor belongs to. If it's null the suit didn't spawn on a station and the sensor doesn't work.
    /// </summary>
    [DataField("station"), AutoNetworkedField]
    public EntityUid? StationId;

    /// <summary>
    /// The server the suit sensor sends it state to.
    /// The suit sensor will try connecting to a new server when no server is connected.
    /// It does this by calling the servers entity system for performance reasons.
    /// </summary>
    [DataField("server")]
    public DeviceAddress? ConnectedServer;

    /// <summary>
    /// The previous mode of the suit. This is used to restore the state when an EMP effect ends.
    /// </summary>
    [DataField, AutoNetworkedField, ViewVariables]
    public SuitSensorMode PreviousMode = SuitSensorMode.SensorOff;

    /// <summary>
    /// The previous locked status of the controls.  This is used to restore the state when an EMP effect ends.
    /// This keeps prisoner jumpsuits/internal implants from becoming unlocked after an EMP.
    /// </summary>
    [DataField, AutoNetworkedField, ViewVariables]
    public bool PreviousControlsLocked;
}
