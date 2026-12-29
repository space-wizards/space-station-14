using Content.Shared.DeviceNetwork;

namespace Content.Client.NetworkConfigurator;

/// <summary>
/// An entry that represents a single device in a device configurator.
/// </summary>
/// <param name="Name">Visible name of the device.</param>
/// <param name="AddressStr">String address representation of the device.</param>
/// <param name="AddressId">Device address.</param>
public record struct DeviceConfiguratorEntry(string Name, string AddressStr, DeviceAddress AddressId);
