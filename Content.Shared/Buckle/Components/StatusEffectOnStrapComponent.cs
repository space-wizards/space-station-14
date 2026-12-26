using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Buckle.Components;

/// <summary>
/// Applies a status effect to the entities strapped to this entity whilst they are strapped.
/// The effect is a permanent status effect that is removed when the entity is unstrapped.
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
    /// If enabled, the effect is only applied while the strap entity is powered.
    /// </summary>
    [DataField]
    public bool RequiresPower;
}
