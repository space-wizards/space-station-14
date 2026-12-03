using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Buckle.Components;

/// <summary>
/// Applies a status effect to the strapped entity whilst it is strapped
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(SharedBuckleSystem))]
public sealed partial class StatusEffectOnStrapComponent : Component
{
    /// <summary>
    /// The status effect which will be applied to the strapped entity.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId StatusEffect;

    /// <summary>
    /// If the thing being buckled to requires power during the status effect
    /// </summary>
    [DataField]
    public bool RequiresPower;
}
