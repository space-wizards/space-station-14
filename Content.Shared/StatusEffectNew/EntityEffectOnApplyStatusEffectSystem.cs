using Content.Shared.EntityEffects;
using Content.Shared.StatusEffectNew.Components;

namespace Content.Shared.StatusEffectNew;

/// <summary>
/// Handler for <see cref="EntityEffectOnApplyStatusEffectComponent"/>.
/// </summary>
public sealed partial class EntityEffectOnApplyStatusEffectSystem : EntitySystem
{
    [Dependency] private SharedEntityEffectsSystem _effects = default!;

    /// <summary> Applies list of entity effects. </summary>
    [SubscribeLocalEvent]
    private void OnStatusEffectApplied(Entity<EntityEffectOnApplyStatusEffectComponent> ent, ref StatusEffectAppliedEvent args)
    {
        _effects.ApplyEffects(args.Target, ent.Comp.Effects);
    }
}
