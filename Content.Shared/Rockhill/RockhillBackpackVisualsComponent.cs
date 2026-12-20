using Robust.Shared.Serialization;

namespace Content.Shared.Rockhill;

[RegisterComponent]
public sealed partial class RockhillBackpackVisualsComponent : Component;

[Serializable, NetSerializable]
public enum RockhillBackpackVisuals : byte
{
    InContainer,
    Bag,
}
