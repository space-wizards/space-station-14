using Content.Shared.Damage.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared.Damage.Systems;

/// <summary>
/// Non-Generic version of <see cref="DamageModelSystemBase{T}"/>.
/// Should not be inherited. Is used for <see cref="AccessAttribute"/> limitations.
/// </summary>
/// <remarks>
/// This is the stupidest thing in the world.
/// You can't define access using Access(oftype(IDamageModelSystem<>))
/// So instead we are giving access using Access(oftype(IDamageModelSystemBase))
/// </remarks>
public abstract partial class DamageModelSystemBase : EntitySystem;

/// <summary>
/// A damage model system - base framework for logic that decides how entity reacts to receiving damage.
/// One entity can react to damage in an array of different ways, each would be its own inheritor of DamageModelSystemBase
/// and DamageModelComponentBase respectively.
/// System to be inherited by damage model systems.
/// </summary>
/// <remark>
/// A damage model usually should be a system which listens to the DamageDealtEvent and then changes a persistent value based on the damage.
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
    /// <summary>
    /// Damage model that this system is dealing with by default.
    /// </summary>
    public abstract ProtoId<DamageModelPrototype> SystemModel { get; }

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
    /// Applies provided damage to the entity.
    /// </summary>
    protected virtual void OnDamageDealt(Entity<T> ent, ref DamageDealtEvent args) { }

    /// <summary>
    /// Clears all damage that is currently persisted from the entity.
    /// </summary>
    /// <remarks>
    /// Sometimes clearing damage isn't as simple as setting a number to 0.
    /// Generally it should reset the damage state back to when it was initialized, similar to rejuvenate.
    /// Avoid also clearing damage in other systems, for example, the bleeding system should not reset
    /// the bloodstream reagent on clear damage. Anything which wants both can call both.
    /// </remarks>
    protected virtual void OnClearAllDamage(Entity<T> ent, ref ClearAllDamageEvent args) { }

    /// <summary>
    /// Checks if entity can be damaged, depending on provided damage information.
    /// </summary>
    /// <remarks>
    /// May be called somewhat frequently, use caching as needed.
    /// null values should return true.
    /// </remarks>
    protected virtual void CanBeDamagedBy(Entity<T> ent, ref GetCanBeDamagedByEvent args) { }

    /// <summary>
    /// Checks if entity can be damaged by a damage container, depending on provided damage information.
    /// </summary>
    /// <remarks>
    /// May be called somewhat frequently, use caching as needed.
    /// null lists should return true.
    /// </remarks>
    protected virtual void CanBeDamagedBy(Entity<T> ent, ref GetCanBeDamagedByContainerEvent args) { }

    /// <summary>
    /// Gets the damage model of the system using <see cref="SystemModel"/>.
    /// </summary>
    /// <remarks>
    /// This should generally not be overridden but instead <see cref="SystemModel"/> should be overridden in the system.
    /// New damage models should be added to <see cref="DamageModelPrototype"/>.
    /// </remarks>
    protected virtual void OnGetDamageModel(Entity<T> ent, ref GetDamageModelEvent args)
    {
        if (!args.Model.Contains(SystemModel))
        {
            args = new GetDamageModelEvent(args.Model.Add(SystemModel));
        }
    }

    /// <summary>
    /// Handles copying damage model persistent data getting copied to clones.
    /// This should not carry over temporary things which you wouldn't expect a clone to have.
    /// </summary>
    protected virtual void CopyDamageableComponent(Entity<T> source, ref DamageModelCloningEvent args) { }
}
