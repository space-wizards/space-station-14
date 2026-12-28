using System.Numerics;
using Content.Shared.Database;
using Content.Shared.Body;
using Content.Shared.Gibbing;

namespace Content.Shared.EntityEffects.Effects;

/// <summary>
/// Makes this entity Gib using its <see cref="BodyComponent"/>.
/// </summary>
/// <inheritdoc cref="EntityEffectSystem{T,TEffect}"/>
public sealed partial class GibEntityEffectSystem : EntityEffectSystem<BodyComponent, Gib>
{
    [Dependency] private GibbingSystem _gibbing = default!;

    protected override void Effect(Entity<BodyComponent> entity, ref EntityEffectEvent<Gib> args)
    {
        _gibbing.Gib(entity, args.Effect.DropGibs, args.Effect.ScatterIntensity, args.Effect.ScatterDirection, args.Effect.ScatterAngle, args.Effect.ScatterRadially);
    }
}

/// <inheritdoc cref="EntityEffect"/>
public sealed partial class Gib : EntityEffectBase<Gib>
{
    /// <summary>
    /// Optional override for if the entity should drop any organs or not.
    /// </summary>
    [DataField]
    public bool DropGibs = true;

    /// <summary>
    /// Optional override for how far the gibs will fly.
    /// </summary>
    [DataField]
    public float ScatterIntensity;

    /// <summary>
    /// Optional override for the direction the gibs will fly.
    /// </summary>
    [DataField]
    public Vector2? ScatterDirection;

    /// <summary>
    /// Optional override for the direction the gibs will fly.
    /// </summary>
    [DataField]
    public Angle ScatterAngle;

    /// <summary>
    /// Delete the entity with the explosion?
    /// </summary>
    [DataField]
    public bool ScatterRadially = true;

    /// <summary>
    /// The entity doing the gibbing, not the one being gibbed.
    /// </summary>
    [DataField]
    public EntityUid? Gibber;

    public override LogImpact? Impact => LogImpact.High;
}
