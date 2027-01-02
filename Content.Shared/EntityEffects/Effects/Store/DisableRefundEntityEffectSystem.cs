using Content.Shared.Store;
using Content.Shared.Store.Components;

namespace Content.Shared.EntityEffects.Effects.Store;

/// <summary>
/// Enables or disables store refunds depending on the value.
/// </summary>
/// <inheritdoc cref="EntityEffectSystem{T, TEffect}"/>
public sealed partial class DisableRefundEntityEffectSystem : EntityEffectSystem<StoreComponent, DisableRefund>
{
    [Dependency] private SharedStoreSystem _store = default!;

    protected override void Effect(Entity<StoreComponent> entity, ref EntityEffectEvent<DisableRefund> args)
    {
        _store.SetRefund(entity.AsNullable(), args.Effect.Enable);
    }
}

/// <inheritdoc cref="EntityEffect"/>
public sealed partial class DisableRefund : EntityEffectBase<DisableRefund>
{
    [DataField]
    public bool Enable;
}
