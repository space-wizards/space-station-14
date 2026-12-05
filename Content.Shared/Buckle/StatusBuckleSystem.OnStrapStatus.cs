using Content.Shared.Buckle.Components;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Power;
using Content.Shared.StatusEffectNew;

namespace Content.Shared.Buckle;

public abstract partial class SharedBuckleSystem
{
    [Dependency] private StatusEffectsSystem _statusEffects = default!;
    [Dependency] private SharedPowerReceiverSystem _powerReceiver = default!;

    private void UpdateStrapStatus(Entity<StrapComponent, StatusEffectOnStrapComponent> ent, EntityUid buckled)
    {
        if (ent.Comp1.BuckledEntities.Contains(buckled)
            && (!ent.Comp2.RequiresPower || _powerReceiver.IsPowered(ent.Owner)))
        {
            if (!_statusEffects.HasStatusEffect(buckled, ent.Comp2.StatusEffect))
                _statusEffects.TryUpdateStatusEffectDuration(buckled, ent.Comp2.StatusEffect, out _);
        }
        else
        {
            _statusEffects.TryRemoveStatusEffect(buckled, ent.Comp2.StatusEffect);
        }
    }

    [SubscribeLocalEvent]
    private void OnStrapped(Entity<StatusEffectOnStrapComponent> ent, ref StrappedEvent args)
    {
        if (!TryComp<StrapComponent>(ent, out var strap))
            return;

        UpdateStrapStatus((ent.Owner, strap, ent.Comp), args.Buckle);
    }

    [SubscribeLocalEvent]
    private void OnUnstrapped(Entity<StatusEffectOnStrapComponent> ent, ref UnstrappedEvent args)
    {
        if (!TryComp<StrapComponent>(ent, out var strap))
            return;

        UpdateStrapStatus((ent.Owner, strap, ent.Comp), args.Buckle);
    }

    [SubscribeLocalEvent]
    private void OnPowerChanged(Entity<StatusEffectOnStrapComponent> ent, ref PowerChangedEvent args)
    {
        if (!ent.Comp.RequiresPower)
            return;

        if (!TryComp<StrapComponent>(ent, out var strap))
            return;

        foreach (var entity in strap.BuckledEntities)
        {
            UpdateStrapStatus((ent.Owner, strap, ent.Comp), entity);
        }
    }
}
