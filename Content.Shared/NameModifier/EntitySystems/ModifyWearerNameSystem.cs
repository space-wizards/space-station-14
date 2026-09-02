using Content.Shared.Clothing;
using Content.Shared.Inventory;
using Content.Shared.NameModifier.Components;
using Content.Shared.StatusEffectNew;

namespace Content.Shared.NameModifier.EntitySystems;

public sealed partial class ModifyWearerNameSystem : EntitySystem
{
    [Dependency] private NameModifierSystem _nameMod = default!;

    [SubscribeLocalEvent]
    private void OnGotEquipped(Entity<ModifyWearerNameComponent> entity, ref ClothingGotEquippedEvent args)
    {
        _nameMod.RefreshNameModifiers(args.Wearer);
    }

    [SubscribeLocalEvent]
    private void OnGotUnequipped(Entity<ModifyWearerNameComponent> entity, ref ClothingGotUnequippedEvent args)
    {
        _nameMod.RefreshNameModifiers(args.Wearer);
    }

    [SubscribeLocalEvent]
    private void OnRefreshNameModifiers(Entity<ModifyWearerNameComponent> entity, ref InventoryRelayedEvent<RefreshNameModifiersEvent> args)
    {
        args.Args.AddModifier(entity.Comp.LocId, entity.Comp.Priority);
    }

    [SubscribeLocalEvent]
    private void OnStatusApplied(Entity<ModifyNameStatusEffectComponent> entity, ref StatusEffectAppliedEvent args)
    {
        _nameMod.RefreshNameModifiers(args.Target);
    }

    [SubscribeLocalEvent]
    private void OnStatusRemoved(Entity<ModifyNameStatusEffectComponent> entity, ref StatusEffectRemovedEvent args)
    {
        _nameMod.RefreshNameModifiers(args.Target);
    }

    [SubscribeLocalEvent]
    private void OnStatusRefreshNameModifiers(Entity<ModifyNameStatusEffectComponent> entity, ref StatusEffectRelayedEvent<RefreshNameModifiersEvent> args)
    {
        args.Args.AddModifier(entity.Comp.LocId, entity.Comp.Priority);
    }
}
