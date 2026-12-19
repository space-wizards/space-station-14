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
/// <remark>
/// A damage model is essentially a system which listens to the DamageDealtEvent and then changes a persistent value based on the damage.
/// Examples of damage models are:
/// - Injurable system, which adds damage to a damage tracker and once reaching certain thresholds will either change the mob state or destroy the entity.
/// - Bleeding system, which adds bleeding when the entity is damaged. This bleeding spills reagents from the bloodstream solution.
/// - Revenant essence, while this is also a currency for abilities, it drops while damaged and will kill the revenant once it reaches 0.
/// - Woundable system, which collects damage into wounds on specific organs. These wounds can also cause bleeding.
/// Not all of these systems currently use this system, they will be converted in the future.
/// Some systems listen to DamageDealtEvent for other reasons, like interrupts or NPC aggravation, these are not damage models.
/// </remark>
public abstract partial class DamageModelSystemBase<T> : DamageModelSystemBase
    where T : DamageModelComponentBase
{
    public virtual DamageModel SystemModel => DamageModel.None;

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
    /// <remarks>
    /// Sometimes clearing damage isn't as simple as setting a number to 0.
    /// Generally it should reset the damage state back to when it was initialized, similar to rejuvenate.
    /// Avoid also clearing damage in other systems, for example, the bleeding system should not reset
    /// the bloodstream reagent on clear damage. Anything which wants both can call both.
    /// </remarks>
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
    protected virtual void OnGetDamageModel(Entity<T> ent, ref GetDamageModelEvent args)
    {
        args = args with { Model = SystemModel | args.Model };
    }

    /// <summary>
    /// Override this to describe how this damage model is copied to clones.
    /// This should not carry over temporary things which you wouldn't expect a clone to have.
    /// </summary>
    protected virtual void CopyDamageableComponent(Entity<T> source, ref DamageModelCloningEvent args) { }
}
