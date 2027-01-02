using System.Numerics;
using Content.Shared.Body.Systems;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;
using DrawDepthTag = Robust.Shared.GameObjects.DrawDepth;

namespace Content.Shared.Body.Components;

/// <summary>
/// Component that creates breath particles when entity exhales cold gas.
/// </summary>
/// <remarks> technically it should check for exhaling of hot gas in cold environment, but anyway</remarks>
[RegisterComponent]
[NetworkedComponent]
[Access(typeof(ExhaleVisualsSystem))]
public sealed partial class ExhaleVisualsComponent : Component
{
    /// <summary>
    /// Direction and data that will be used by particle when exhaled entity has same direction.
    /// </summary>
    [DataField]
    public Dictionary<Direction, ExhaleVisualsData> ExhaleData = new();

    /// <summary>
    /// Prototype id of the entity that will be spawned as particle
    /// </summary>
    [DataField]
    public EntProtoId SpawnId = "EffectColdBreath";

    /// <summary>
    /// Maximal temperature of the gas when entity will spawn particles.
    /// </summary>
    /// <remarks>There is no min temperature because this is kinda singleton component and system.</remarks>
    [DataField]
    public float MaxTemperature = 260;
}

[DataDefinition, Serializable, NetSerializable]
public sealed partial class ExhaleVisualsData
{
    /// <summary>
    /// Offset that will be used for spawning of the entity to create in near sprite's mouth
    /// </summary>
    [DataField]
    public Vector2 Offset;

    /// <summary>
    /// DrawDepth of the entity that will be spawned, exist to do not spawn particles on the creator's back when back facing camera.
    /// </summary>
    [DataField(customTypeSerializer: typeof(ConstantSerializer<DrawDepthTag>))]
    public int DrawDepth = DrawDepthTag.Default;

    /// <summary>
    /// Direction that particle will use for moving in animation.
    /// </summary>
    [DataField]
    public Vector2 AnimationDirection;
}
