using Robust.Shared.Prototypes;

namespace Content.Shared.EntityEffects.Effects;

/// <summary>
/// Adds a set of components from an entity prototype to the target entity.
/// </summary>
/// <inheritdoc cref="EntityEffectSystem{T, TEffect}"/>
public sealed partial class AddComponentsFromEntityEffectSystem : EntityEffectSystem<MetaDataComponent, AddComponentsFrom>
{
    protected override void Effect(Entity<MetaDataComponent> entity, ref EntityEffectEvent<AddComponentsFrom> args)
    {
        EntityManager.AddComponents(entity.Owner, ProtoMan.Index(args.Effect.Entity), args.Effect.ReplaceExisting);
    }
}

/// <inheritdoc cref="EntityEffect"/>
public sealed partial class AddComponentsFrom : EntityEffectBase<AddComponentsFrom>
{
    /// <summary>
    /// Components to add to this entity.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Entity;

    /// <summary>
    /// Replace existing components instead of keeping their current configuration.
    /// </summary>
    [DataField]
    public bool ReplaceExisting;
}
