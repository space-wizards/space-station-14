using Content.Shared.EntityEffects;

namespace Content.Shared.StatusEffectNew.Components;

/// <summary>
/// Status effect with that component will apply list of entity effects to entity when status effect is applied.
/// </summary>
[RegisterComponent]
[Access(typeof(EntityEffectOnApplyStatusEffectSystem))]
public sealed partial class EntityEffectOnApplyStatusEffectComponent : Component
{
    /// <summary>
    /// Entity effects applied to entity with status effect.
    /// </summary>
    [DataField(required: true)]
    public EntityEffect[] Effects = Array.Empty<EntityEffect>();
}
