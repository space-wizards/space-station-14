using Content.Shared.EntityEffects;
using Content.Shared.StatusEffectNew.Components;

namespace Content.Shared.StatusEffectNew;

/// <summary>
/// Handler for <see cref="EntityEffectOnRemoveStatusEffectComponent"/>.
/// </summary>
public sealed partial class EntityEffectOnRemoveStatusEffectSystem : EntitySystem
{
    [Dependency] private SharedEntityEffectsSystem _effects = default!;

    /// <summary> Applies list of entity effects. </summary>
    [SubscribeLocalEvent]
    private void OnStatusEffectRemoved(Entity<EntityEffectOnRemoveStatusEffectComponent> ent, ref StatusEffectRemovedEvent args)
    {
        _effects.ApplyEffects(args.Target, ent.Comp.Effects);
    }
}
