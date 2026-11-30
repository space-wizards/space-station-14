using Content.Shared.Actions;
using Content.Shared.Hands;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stealth.Components;

namespace Content.Shared.Stealth;

public abstract partial class StealthSystem
{
    #region Entity Gathering
    [SubscribeLocalEvent]
    private void OnRefreshStealth(Entity<StealthComponent> ent, ref RefreshStealthEvent args)
    {
        TryAddToRefreshEvent(ent, ref args);
    }

    [SubscribeLocalEvent]
    private void OnRefreshStealth(Entity<StealthComponent> ent, ref ActionRelayedEvent<RefreshStealthEvent> args)
    {
        TryAddToRefreshEvent(ent, ref args.Args);
    }

    [SubscribeLocalEvent]
    private void OnRefreshStealth(Entity<StealthComponent> ent, ref StatusEffectRelayedEvent<RefreshStealthEvent> args)
    {
        TryAddToRefreshEvent(ent, ref args.Args);
    }

    [SubscribeLocalEvent]
    private void OnRefreshStealth(Entity<StealthComponent> ent, ref InventoryRelayedEvent<RefreshStealthEvent> args)
    {
        TryAddToRefreshEvent(ent, ref args.Args);
    }

    [SubscribeLocalEvent]
    private void OnRefreshStealth(Entity<StealthComponent> ent, ref HeldRelayedEvent<RefreshStealthEvent> args)
    {
        TryAddToRefreshEvent(ent, ref args.Args);
    }

    /// <summary>
    /// Adds an entity to a <see cref="RefreshStealthEvent"/>.
    /// </summary>
    private void TryAddToRefreshEvent(Entity<StealthComponent> ent, ref RefreshStealthEvent args)
    {
        // This stealth only cares about itself, so we shouldn't refresh it for others.
        if (ent.Owner != args.Target && ent.Comp.Innate)
            return;

        if (!ent.Comp.Enabled || ent.Comp.LifeStage > ComponentLifeStage.Running)
            return;

        if (!ent.Comp.EnabledOnDeath && _mobState.IsDead(args.Target))
            return;

        args.Entities.Add(ent);
    }
    #endregion

    #region Refresh Methods
    [SubscribeLocalEvent]
    private void OnActionGotAdded(Entity<StealthComponent> ent, ref ActionGotAddedEvent args)
    {
        RefreshTargetStealth(ent, args.Container);
    }

    [SubscribeLocalEvent]
    private void OnActionGotRemoved(Entity<StealthComponent> ent, ref ActionGotRemovedEvent args)
    {
        RefreshTargetStealth(ent, args.Container);
    }

    [SubscribeLocalEvent]
    private void OnStealthStatusApplied(Entity<StealthComponent> ent, ref StatusEffectAppliedEvent args)
    {
        TryRefreshStealthForTarget(ent, args.Target);
    }

    [SubscribeLocalEvent]
    private void OnStealthStatusRemoved(Entity<StealthComponent> ent, ref StatusEffectRemovedEvent args)
    {
        TryRefreshStealthForTarget(ent, args.Target);
    }

    [SubscribeLocalEvent]
    private void OnGotEquipped(Entity<StealthComponent> ent, ref GotEquippedEvent args)
    {
        TryRefreshStealthForTarget(ent, args.EquipTarget);
    }

    [SubscribeLocalEvent]
    private void OnGotUnequipped(Entity<StealthComponent> ent, ref GotUnequippedEvent args)
    {
        TryRefreshStealthForTarget(ent, args.EquipTarget);
    }

    [SubscribeLocalEvent]
    private void OnGotEquippedHand(Entity<StealthComponent> ent, ref GotEquippedHandEvent args)
    {
        TryRefreshStealthForTarget(ent, args.User);
    }

    [SubscribeLocalEvent]
    private void OnGotUnequippedHand(Entity<StealthComponent> ent, ref GotUnequippedHandEvent args)
    {
        TryRefreshStealthForTarget(ent, args.User);
    }

    /// <summary>
    /// Conditionally refreshes the stealth for an entity.
    /// This should not be public, call <see cref="RefreshStealth"/> directly instead.
    /// </summary>
    private void TryRefreshStealthForTarget(Entity<StealthComponent> ent, EntityUid target)
    {
        if (!ent.Comp.Innate)
            RefreshStealth(target);
    }
    #endregion
}
