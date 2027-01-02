using Content.Shared.EntityEffects.Context;
using Robust.Shared.Prototypes;

namespace Content.Shared.EntityEffects.Effects;

/// <summary>
/// Applies a sequence of effects that can pass some information to each other to an entity.
/// </summary>
/// <inheritdoc cref="EntityEffectSystem{T, TEffect}"/>
public sealed partial class SequenceEntityEffectSystem : EntityEffectSystem<MetaDataComponent, SequenceEffect>
{
    [Dependency] private SharedEntityEffectsSystem _effects = default!;

    protected override void Effect(Entity<MetaDataComponent> entity, ref EntityEffectEvent<SequenceEffect> args)
    {
        var context = EntityEffectContext.GetContext();
        try
        {
            foreach (var effect in args.Effect.Effects)
            {
                _effects.TryApplyEffect(entity.Owner, effect, args.Scale, args.User, context);
            }
        }
        finally
        {
            EntityEffectContext.ReturnContext(context);
        }
    }
}

/// <inheritdoc cref="EntityEffect"/>
public sealed partial class SequenceEffect : EntityEffectBase<SequenceEffect>
{
    [DataField(required: true)]
    public EntityEffect[] Effects;

    public SequenceEffect(EntityEffect[] effects)
    {
        Effects = effects;
    }

    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys) => null;
}
