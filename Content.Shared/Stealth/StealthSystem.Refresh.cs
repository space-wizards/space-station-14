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
        if (!ent.Comp.Enabled || ent.Comp.LifeStage > ComponentLifeStage.Running)
            return;

        if (!ent.Comp.EnabledOnDeath && _mobState.IsDead(args.Target))
            return;

        args.Entities.Add(ent);
    }

    [SubscribeLocalEvent]
    private void OnRefreshStealth(Entity<StealthComponent> ent, ref StatusEffectRelayedEvent<RefreshStealthEvent> args)
    {
        if (!ent.Comp.Enabled || ent.Comp.LifeStage > ComponentLifeStage.Running)
            return;

        if (!ent.Comp.EnabledOnDeath && _mobState.IsDead(args.Args.Target))
            return;

        args.Args.Entities.Add(ent);
    }

    [SubscribeLocalEvent]
    private void OnRefreshStealth(Entity<StealthComponent> ent, ref InventoryRelayedEvent<RefreshStealthEvent> args)
    {
        if (!ent.Comp.Enabled || ent.Comp.LifeStage > ComponentLifeStage.Running)
            return;

        if (!ent.Comp.EnabledOnDeath && _mobState.IsDead(args.Args.Target))
            return;

        args.Args.Entities.Add(ent);
    }

    [SubscribeLocalEvent]
    private void OnRefreshStealth(Entity<StealthComponent> ent, ref HeldRelayedEvent<RefreshStealthEvent> args)
    {
        if (!ent.Comp.Enabled || ent.Comp.LifeStage > ComponentLifeStage.Running)
            return;

        if (!ent.Comp.EnabledOnDeath && _mobState.IsDead(args.Args.Target))
            return;

        args.Args.Entities.Add(ent);
    }
    #endregion

    #region Refresh Methods
    [SubscribeLocalEvent]
    private void OnStealthStatusApplied(Entity<StealthComponent> ent, ref StatusEffectAppliedEvent args)
    {
        if (!ent.Comp.Innate)
            RefreshStealth(args.Target);
    }

    [SubscribeLocalEvent]
    private void OnStealthStatusRemoved(Entity<StealthComponent> ent, ref StatusEffectRemovedEvent args)
    {
        if (!ent.Comp.Innate)
            RefreshStealth(args.Target);
    }

    [SubscribeLocalEvent]
    private void OnGotEquipped(Entity<StealthComponent> ent, ref GotEquippedEvent args)
    {
        if (!ent.Comp.Innate)
            RefreshStealth(args.EquipTarget);
    }

    [SubscribeLocalEvent]
    private void OnGotUnequipped(Entity<StealthComponent> ent, ref GotUnequippedEvent args)
    {
        if (!ent.Comp.Innate)
            RefreshStealth(args.EquipTarget);
    }

    [SubscribeLocalEvent]
    private void OnGotEquippedHand(Entity<StealthComponent> ent, ref GotEquippedHandEvent args)
    {
        if (!ent.Comp.Innate)
            RefreshStealth(args.User);
    }

    [SubscribeLocalEvent]
    private void OnGotUnequippedHand(Entity<StealthComponent> ent, ref GotUnequippedHandEvent args)
    {
        if (!ent.Comp.Innate)
            RefreshStealth(args.User);
    }
    #endregion
}
