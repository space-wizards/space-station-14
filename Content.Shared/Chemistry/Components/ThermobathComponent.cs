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
    /// Selects whether the thermobath heats, cools, or chooses automatically based on the target temperature.
    /// </summary>
    [DataField, AutoNetworkedField]
    public ThermobathMode Mode = ThermobathMode.Auto;

    /// <summary>
    /// Target temperature in kelvin.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float Setpoint = Atmospherics.T20C;

    /// <summary>
    /// Maximum allowed target temperature.
    /// </summary>
    [DataField]
    public float MaxTemperature = 573.15f; // 300 °C, taken from HUBER CC-308B datasheet

    /// <summary>
    /// Minimum allowed target temperature.
    /// </summary>
    [DataField]
    public float MinTemperature = 253.15f; // -20 °C, taken from HUBER CC-308B datasheet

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

[Serializable, NetSerializable]
public sealed class ThermobathPowerChangedMessage(bool enabled) : BoundUserInterfaceMessage
{
    public readonly bool Enabled = enabled;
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
    /// <summary> Tries to cool solution if it is above the target temperature, does nothing otherwise. </summary>
    Cooling = 0,
    /// <summary> Automatically chooses heating or cooling based on the target temperature. </summary>
    Auto = 1,
    /// <summary> Tries to heat solution if it is below the target temperature, does nothing otherwise. </summary>
    Heating = 2
}

[Serializable, NetSerializable]
public enum ThermobathUiKey : byte
{
    Key
}
