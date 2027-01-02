using JetBrains.Annotations;
using Robust.Shared.Serialization;

namespace Content.Shared.Chemistry;

[Serializable, NetSerializable]
public enum ThermobathVisuals : byte
{
    HasBeaker,
    ActiveMode,
    Lid
}

[Serializable, NetSerializable]
public enum ThermobathLidState : byte
{
    Open,
    Idle,
    Heating,
    Cooling
}

[UsedImplicitly]
public enum ThermobathVisualLayers : byte
{
    Activity,
    Beaker,
    Lid
}
