using System.Numerics;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;
using DrawDepthTag = Robust.Shared.GameObjects.DrawDepth;

namespace Content.Shared.Body.Components;

/// <summary>
/// This is used for...
/// </summary>
[RegisterComponent]
[NetworkedComponent]
public sealed partial class ExhaleVisualsComponent : Component
{
    [DataField]
    public Dictionary<Direction, ExhaleVisualsData> ExhaleData = new();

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

    [DataField(customTypeSerializer: typeof(ConstantSerializer<DrawDepthTag>))]
    public int DrawDepth = DrawDepthTag.Default;

    /// <summary>
    /// allows you to attach different maps for layers of different sizes.
    /// </summary>
    [DataField]
    public Vector2 AnimationOffset;
}
