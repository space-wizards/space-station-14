using Content.Shared.DeviceNetwork.Components;
using Content.Shared.DeviceNetwork.Systems;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared.DeviceNetwork;

/// <summary>
/// A wrapper struct that represents a device address.
/// </summary>
[DataRecord, Serializable, NetSerializable]
public readonly partial record struct DeviceAddress(int AddressId)
{
    public static readonly DeviceAddress Invalid = new(0);

    public static implicit operator DeviceAddress(LocDeviceAddress address)
    {
        return address.AddressId;
    }

    public bool IsValid()
    {
        return AddressId != 0;
    }

    [Access(typeof(DeviceAddress))]
    public override string ToString()
    {
        return AddressId.ToString(); // This is what's visible in VV
    }
}

/// <summary>
/// A pair of a <see cref="DeviceAddress"/> and its locale prefix.
/// This is enough to fully reconstruct a full string of this device using <see cref="DeviceNetworkSystem"/>.
/// </summary>
[DataDefinition, Serializable, NetSerializable]
public readonly partial struct LocDeviceAddress(DeviceAddress addressId, LocId? prefix) : IEquatable<DeviceAddress>, IEquatable<LocDeviceAddress>
{
    [DataField]
    public readonly DeviceAddress AddressId = addressId;

    [DataField]
    public readonly LocId? Prefix = prefix;

    public static implicit operator LocDeviceAddress((DeviceAddress AddressId, LocId? Prefix) tuple)
    {
        return new LocDeviceAddress(tuple.AddressId, tuple.Prefix);
    }

    public static implicit operator LocDeviceAddress(DeviceNetworkComponent component)
    {
        return new LocDeviceAddress(component.Address, component.Prefix);
    }

    public bool Equals(LocDeviceAddress? other)
    {
        return other != null && AddressId == other.Value.AddressId;
    }

    [Access(typeof(LocDeviceAddress))]
    public override string ToString()
    {
        DebugTools.Assert($"Use {nameof(DeviceNetworkSystem.GetAddress)} method instead");
        return AddressId.AddressId.ToString(); // We should return at least *something*
    }

    public bool Equals(LocDeviceAddress other)
    {
        return AddressId.Equals(other.AddressId) && Nullable.Equals(Prefix, other.Prefix);
    }

    public bool Equals(DeviceAddress other)
    {
        return AddressId.Equals(other);
    }

    public override bool Equals(object? obj)
    {
        return obj is LocDeviceAddress other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(AddressId, Prefix);
    }

    public static bool operator ==(LocDeviceAddress left, LocDeviceAddress right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(LocDeviceAddress left, LocDeviceAddress right)
    {
        return !left.Equals(right);
    }
}
