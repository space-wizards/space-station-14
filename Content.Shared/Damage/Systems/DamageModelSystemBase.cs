using Content.Shared.Damage.Components;

namespace Content.Shared.Damage.Systems;

/// <summary>
/// This is the stupidest thing in the world.
/// You can't define access using Access(oftype(IDamageModelSystem<>))
/// So instead we are giving access using Access(oftype(IDamageModelSystemBase))
/// </summary>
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

    protected virtual void OnDamageDealt(Entity<T> ent, ref DamageDealtEvent args) { }

    protected virtual void OnClearAllDamage(Entity<T> ent, ref ClearAllDamageEvent args) { }

    protected virtual void CanBeDamagedBy(Entity<T> ent, ref GetCanBeDamagedByEvent args) { }

    protected virtual void CanBeDamagedBy(Entity<T> ent, ref GetCanBeDamagedByContainerEvent args) { }

    protected virtual void OnGetDamageModel(Entity<T> ent, ref GetDamageModelEvent args) { }

    protected virtual void CopyDamageableComponent(Entity<T> source, ref DamageModelCloningEvent args) { }
}
