using System.Numerics;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Server.Body.Components;

/// <summary>
/// This is used for...
/// </summary>
[RegisterComponent]
public sealed partial class ExhaleVisualsComponent : Component
{
    [DataField]
    public Dictionary<Direction, ExhaleVisualsData> Offsets = new();

    [DataField]
    public EntProtoId SpawnId = "EffectColdBreath";

    [DataField]
    public float MaxTemperature = 260;
}

[DataDefinition, Serializable, NetSerializable]
public sealed partial class ExhaleVisualsData
{
    /// <summary>
    /// allows you to attach different maps for layers of different sizes.
    /// </summary>
    [DataField]
    public Vector2 Offset;

    [DataField]
    public int DrawDepth;
}
