namespace Content.Shared.DeviceNetwork.Payloads;

/// <summary>
/// A payload for the Apc net switch.
/// </summary>
[DataRecord]
public partial record struct ApcNetTogglePayload(bool Enabled) : INetworkPayload;
