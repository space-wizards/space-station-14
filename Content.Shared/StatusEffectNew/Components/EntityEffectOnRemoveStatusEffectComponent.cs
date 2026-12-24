using Content.Shared.EntityEffects;

namespace Content.Shared.StatusEffectNew.Components;

/// <summary>
/// Status effect with that component will apply list of entity effects to entity when status effect is removed.
/// </summary>
[RegisterComponent]
[Access(typeof(EntityEffectOnRemoveStatusEffectSystem))]
public sealed partial class EntityEffectOnRemoveStatusEffectComponent : Component
{
    /// <summary>
    /// Entity effects applied to entity when status effect removed.
    /// </summary>
    [DataField(required: true)]
    public EntityEffect[] Effects = Array.Empty<EntityEffect>();
}
