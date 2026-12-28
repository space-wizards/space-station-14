using Robust.Shared.Serialization;

namespace Content.Shared.Chemistry;

[Serializable, NetSerializable]
public enum ThermobathVisuals : byte
{
    HasBeaker,
    ActiveMode
}

public enum ThermobathVisualLayers : byte
{
    Heating,
    Cooling,
    Open,
    Beaker,
    LidIdle,
    LidCooling,
    LidHeating
}
