using Content.Shared.EntityEffects;

namespace Content.Shared.StatusEffectNew.Components;

[RegisterComponent]
public sealed partial class EntityEffectOnApplyStatusEffectComponent : Component
{
    /// <summary>
    /// Entity effects applied to entity with status effect.
    /// </summary>
    [DataField(required: true)]
    public EntityEffect[] Effects = Array.Empty<EntityEffect>();
}
