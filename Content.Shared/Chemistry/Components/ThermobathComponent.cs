using Content.Shared.Atmos;
using Content.Shared.Chemistry.EntitySystems;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.Chemistry.Components;

/// <summary>
/// Marks a device that heats or cools solutions in an inserted container.
/// </summary>
[RegisterComponent, NetworkedComponent, Access(typeof(ThermobathSystem))]
[AutoGenerateComponentState(true)]
public sealed partial class ThermobathComponent : Component
{
    public const string BeakerSlotId = "beakerSlot";

    /// <summary>
    /// Selects a temperature preset or manual setpoint control.
    /// </summary>
    [DataField, AutoNetworkedField]
    public ThermobathMode TemperatureMode = ThermobathMode.Manual;

    /// <summary>
    /// Target temperature in kelvin.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float Setpoint = Atmospherics.T20C;

    /// <summary>
    /// Maximum allowed target temperature.
    /// </summary>
    [DataField]
    public float MaxTemperature = Atmospherics.T0C + 300f; // From the HUBER CC-308B datasheet

    /// <summary>
    /// Minimum allowed target temperature.
    /// </summary>
    [DataField]
    public float MinTemperature = Atmospherics.T0C - 20f; // From the HUBER CC-308B datasheet

    /// <summary>
    /// Heating power in watts.
    /// </summary>
    [DataField]
    public float HeatingPower = 200f;

    /// <summary>
    /// Cooling power in watts.
    /// </summary>
    [DataField]
    public float CoolingPower = 60f;

    /// <summary>
    /// Minimum energy change per regulator update in joules.
    /// </summary>
    public float MinEnergy;

    /// <summary>
    /// Maximum energy change per regulator update in joules.
    /// </summary>
    public float MaxEnergy;
}

/// <summary>
/// Requests change of the target temperature for the thermobath.
/// </summary>
/// <param name="setpoint"> The target temperature. </param>
[Serializable, NetSerializable]
public sealed class ThermobathSetpointChangedMessage(float setpoint) : BoundUserInterfaceMessage
{
    /// <summary>
    /// The target temperature to set for the thermobath
    /// </summary>
    public readonly float Setpoint = setpoint;
}

/// <summary>
/// Requests change of mode for the thermobath.
/// </summary>
/// <param name="mode">The mode to set.</param>
[Serializable, NetSerializable]
public sealed class ThermobathModeChangedMessage(ThermobathMode mode) : BoundUserInterfaceMessage
{
    /// <summary> The mode to set for the thermobath. </summary>
    public readonly ThermobathMode Mode = mode;
}

/// <summary>
/// Mode in which the thermobath operates.
/// </summary>
[Serializable, NetSerializable]
public enum ThermobathMode : byte
{
    Min = 0,
    Manual = 1,
    Max = 2
}

[Serializable, NetSerializable]
public enum ThermobathUiKey : byte
{
    Key
}
