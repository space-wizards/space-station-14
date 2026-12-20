using Robust.Shared.GameStates;

namespace Content.Shared.DeviceNetwork.Components;

/// <summary>
/// A singleton entity that manages the global device address key
/// used to randomize <see cref="DeviceAddress"/> IDs into random HEX strings.
/// </summary>
// TODO GAME TICKER: this should be a component on the round entity
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class DeviceAddressManagerComponent : Component
{
    /// <summary>
    /// A key assigned for the round that is hashed with a device address
    /// to then be converted into HEX.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int Key;

    /// <summary>
    /// Last known device address.
    /// Not networked for security.
    /// </summary>
    [DataField]
    public int LastAddress;

    /// <summary>
    /// A dictionary of occupied Device addresses and corresponding <see cref="EntityUid"/>.
    /// The entity stores is not guaranteed to be valid.
    /// </summary>
    [ViewVariables]
    public readonly Dictionary<int, EntityUid> OccupiedAddresses = new();
}
