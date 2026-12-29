using System.Linq;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeviceNetwork;

/// <summary>
/// A helper class for localization of frequencies and device network IDs.
/// </summary>
public static class DeviceLocalizationHelpers
{
    /// <summary>
    /// A helper method to get the frequency string representation.
    /// </summary>
    /// <remarks>
    /// Decimal point separates the last digit, and a zero gets added at the end if the frequency is 2 digits or fewer.
    /// </remarks>
    public static string FrequencyToString(DeviceFrequency? frequency)
    {
        return frequency == null ? string.Empty : frequency.Value.ToString();
    }

    /// <summary>
    /// Gets the readable string from an array of device network prototype IDs,
    /// represented by their names separated with commas.
    /// </summary>
    public static string GetDeviceNetIdString(ProtoId<DeviceNetworkPrototype>[] deviceNets, IPrototypeManager manager)
    {
        return string.Join(", ", deviceNets.Select(id => Loc.GetString(manager.Index(id).Name)));
    }
}
