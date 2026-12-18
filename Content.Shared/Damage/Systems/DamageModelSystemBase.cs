using Content.Shared.Damage.Components;

namespace Content.Shared.Damage.Systems;

/// <summary>
/// Generic version of <see cref="DamageModelSystemBase{T}"/>.
/// Should not be inherited.
/// </summary>
/// <remarks>
/// This is the stupidest thing in the world.
/// You can't define access using Access(oftype(IDamageModelSystem<>))
/// So instead we are giving access using Access(oftype(IDamageModelSystemBase))
/// </remarks>
public abstract partial class DamageModelSystemBase : EntitySystem { }

/// <summary>
/// System to be inherited by damage model systems.
/// </summary>
public abstract partial class DamageModelSystemBase<T> : DamageModelSystemBase
    where T : DamageModelComponentBase
{
    [Dependency] protected DamageableSystem Damageable = default!;

    [Dependency] protected EntityQuery<DamageableComponent> DamageableQuery = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<T, DamageDealtEvent>(OnDamageDealt);
        SubscribeLocalEvent<T, ClearAllDamageEvent>(OnClearAllDamage);
        SubscribeLocalEvent<T, GetCanBeDamagedByEvent>(CanBeDamagedBy);
        SubscribeLocalEvent<T, GetCanBeDamagedByContainerEvent>(CanBeDamagedBy);
        SubscribeLocalEvent<T, GetDamageModelEvent>(OnGetDamageModel);
        SubscribeLocalEvent<T, DamageModelCloningEvent>(CopyDamageableComponent);
    }

    /// <summary>
    /// Override this to describe how damage is applied to the entity.
    /// </summary>
    protected virtual void OnDamageDealt(Entity<T> ent, ref DamageDealtEvent args) { }

    /// <summary>
    /// Override this to describe how all damage is cleared.
    /// </summary>
    protected virtual void OnClearAllDamage(Entity<T> ent, ref ClearAllDamageEvent args) { }

    /// <summary>
    /// Override this to describe is an entity can be damage by a damage type.
    /// </summary>
    /// <remarks>
    /// May be called somewhat frequently, use caching as needed.
    /// </remarks>
    protected virtual void CanBeDamagedBy(Entity<T> ent, ref GetCanBeDamagedByEvent args) { }

    /// <summary>
    /// Override this to describe is an entity can be damage by a damage container.
    /// </summary>
    /// <remarks>
    /// May be called somewhat frequently, use caching as needed.
    /// </remarks>
    protected virtual void CanBeDamagedBy(Entity<T> ent, ref GetCanBeDamagedByContainerEvent args) { }

    /// <summary>
    /// Override this to describe tell the event what damage model is listening.
    /// </summary>
    /// <remarks>
    /// New damage models should be added to <see cref="DamageModel"/>.
    /// You may also want to check for other damage models applying first.
    /// You could have multiple damage models applied at the same time but they should
    /// be explicitly compatible here and otherwise debug assert.
    /// </remarks>
    protected virtual void OnGetDamageModel(Entity<T> ent, ref GetDamageModelEvent args) { }

    /// <summary>
    /// Override this to describe how this damage model is copied to clones.
    /// This should not carry over temporary things which you wouldn't expect a clone to have.
    /// </summary>
    protected virtual void CopyDamageableComponent(Entity<T> source, ref DamageModelCloningEvent args) { }
}
