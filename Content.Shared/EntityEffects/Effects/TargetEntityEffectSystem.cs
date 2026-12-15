using Content.Shared.EntityEffects.Context;

namespace Content.Shared.EntityEffects.Effects;

/// <summary>
/// Applied an effect to the input context target entity.
/// </summary>
public sealed partial class TargetEntityEffectSystem : EntityEffectSystem<MetaDataComponent, TargetEffect>
{
    [Dependency] private SharedEntityEffectsSystem _effects = default!;

    protected override void Effect(Entity<MetaDataComponent> entity, ref EntityEffectEvent<TargetEffect> args)
    {
        var span = args.Context.GetCollection(args.Effect.TargetIn).Span;
        foreach (var target in span)
        {
            _effects.TryApplyEffect(target, args.Effect.Effect, args.Scale, args.User);
        }
    }
}

/// <inheritdoc cref="EntityEffect"/>
public sealed partial class TargetEffect : EntityEffectBase<TargetEffect>, IInSequenceEntityEffect
{
    [DataField(required: true)]
    public EntityEffectCollectionKey<EntityUid> TargetIn;

    [DataField(required: true)]
    public EntityEffect Effect;

    public IEntityEffectContextKey?[] InKeys => [TargetIn];
}
