using Content.Shared.Body.Components;
using Content.Shared.Body.Events;
using Content.Shared.Damage.Systems;

namespace Content.Shared.Body.Systems;

/// <summary>
/// This is the stupidest thing in the world.
/// You can't define access using Access(oftype(IBloodLossSystem<>))
/// So instead we are giving access using Access(oftype(IBloodLossSystemBase))
/// </summary>
public abstract partial class IBloodLossSystemBase : EntitySystem { }

/// <summary>
/// System to be inherited by systems which describes how a mob will bleed when reacting to damage.
/// </summary>
public abstract partial class IBloodLossSystem<T> : IBloodLossSystemBase
    where T : IBloodLossComponent
{
    [Dependency] protected DamageableSystem Damageable = default!;
    [Dependency] protected BloodstreamSystem Bloodstream = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<T, DamageDealtEvent>(OnDamageDealt);
        SubscribeLocalEvent<T, TickModifyBleedEvent>(OnTickModifyBleedEvent);
        SubscribeLocalEvent<T, ModifyBleedEvent>(OnModifyBleedEvent);
        SubscribeLocalEvent<T, ClearBleedingEvent>(OnClearBleedingEvent);
        SubscribeLocalEvent<T, TickBleedDamage>(TickBleedDamage);
        SubscribeLocalEvent<T, BloodStreamCloningEvent>(CopyBleedableComponent);
    }

    protected virtual void OnDamageDealt(Entity<T> ent, ref DamageDealtEvent args) { }

    protected virtual void OnTickModifyBleedEvent(Entity<T> ent, ref TickModifyBleedEvent args) { }

    protected virtual void OnModifyBleedEvent(Entity<T> ent, ref ModifyBleedEvent args) { }

    protected virtual void OnClearBleedingEvent(Entity<T> ent, ref ClearBleedingEvent args) { }

    protected virtual void TickBleedDamage(Entity<T> ent, ref TickBleedDamage args) { }

    protected virtual void CopyBleedableComponent(Entity<T> source, ref BloodStreamCloningEvent args) { }
}
