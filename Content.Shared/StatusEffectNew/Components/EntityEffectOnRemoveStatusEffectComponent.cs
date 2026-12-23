using Content.Shared.EntityEffects;

namespace Content.Shared.StatusEffectNew.Components;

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
