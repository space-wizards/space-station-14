using Content.Shared.Nutrition.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.Actions.Components;

/// <summary>
/// Means this action will drain the holder's satiation while toggled.
/// </summary>
[RegisterComponent, NetworkedComponent, Access(typeof(ActionDrainsSatiationSystem))]
[AutoGenerateComponentState(fieldDeltas: true), AutoGenerateComponentPause]
public sealed partial class ActionDrainsSatiationComponent : Component
{
    /// <summary>
    /// How much of the specified <see cref="SatiationType"/> is removed by this effect every <see cref="Delay"/>.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float Amount = 1f;

    /// <summary>
    /// The type of satiation to modify.
    /// </summary>
    [DataField(required: true), AutoNetworkedField]
    public ProtoId<SatiationTypePrototype> SatiationType;

    /// <summary>
    /// Whether the action should be toggled off when satiation cannot be drained further.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Untoggle = true;

    /// <summary>
    /// How often the satiation will be drained.
    /// </summary>
    [DataField, AutoNetworkedField]
    public TimeSpan Delay = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Next time we will drain satiation.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer))]
    [AutoNetworkedField, AutoPausedField]
    public TimeSpan NextUpdate = TimeSpan.Zero;
}
