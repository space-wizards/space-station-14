using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Shared.Armor;
using Content.Shared.Clothing.Components;
using Content.Shared.DoAfter;
using Content.Shared.Gibbing;
using Content.Shared.Hands;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory.Events;
using Content.Shared.Item;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Strip;
using Content.Shared.Strip.Components;
using Content.Shared.Throwing;
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared.Inventory;

public abstract partial class InventorySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = default!;
    [Dependency] private SharedInteractionSystem _interactionSystem = default!;
    [Dependency] private SharedItemSystem _item = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _containerSystem = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _handsSystem = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private EntityWhitelistSystem _whitelistSystem = default!;
    [Dependency] private SharedStrippableSystem _strippable = default!;
    [Dependency] private ThrowingSystem _throwingSystem = default!;

    private static readonly ProtoId<ItemSizePrototype> PocketableItemSize = "Small";

    private void InitializeEquip()
    {
        //these events ensure that the client also gets its proper events raised when getting its containerstate updated
        SubscribeLocalEvent<InventoryComponent, EntInsertedIntoContainerMessage>(OnEntInserted);
        SubscribeLocalEvent<InventoryComponent, EntRemovedFromContainerMessage>(OnEntRemoved);

        SubscribeLocalEvent<InventoryComponent, BeingGibbedEvent>(OnBeingGibbed);

        SubscribeAllEvent<UseSlotNetworkMessage>(OnUseSlot);
    }

    private void OnEntRemoved(EntityUid uid, InventoryComponent component, EntRemovedFromContainerMessage args)
    {
        if (!TryGetSlot(uid, args.Container.ID, out var slotDef, inventory: component))
            return;

        var unequippedEvent = new DidUnequipEvent(uid, args.Entity, slotDef);
        RaiseLocalEvent(uid, unequippedEvent, true);

        var gotUnequippedEvent = new GotUnequippedEvent(uid, args.Entity, slotDef);
        RaiseLocalEvent(args.Entity, gotUnequippedEvent, true);
    }

    private void OnEntInserted(EntityUid uid, InventoryComponent component, EntInsertedIntoContainerMessage args)
    {
        if (!TryGetSlot(uid, args.Container.ID, out var slotDef, inventory: component))
            return;

        var equippedEvent = new DidEquipEvent(uid, args.Entity, slotDef);
        RaiseLocalEvent(uid, equippedEvent, true);

        var gotEquippedEvent = new GotEquippedEvent(uid, args.Entity, slotDef);
        RaiseLocalEvent(args.Entity, gotEquippedEvent, true);
    }

    /// <summary>
    ///     Will attempt to equip or unequip an item to/from the clicked slot. If the user clicked on an occupied slot
    ///     with some entity, will instead attempt to interact with this entity.
    /// </summary>
    private void OnUseSlot(UseSlotNetworkMessage ev, EntitySessionEventArgs eventArgs)
    {
        if (eventArgs.SenderSession.AttachedEntity is not { Valid: true } actor)
            return;

        if (!TryComp(actor, out InventoryComponent? inventory) || !TryComp<HandsComponent>(actor, out var hands))
            return;

        var held = _handsSystem.GetActiveItem((actor, hands));
        TryGetSlotEntity(actor, ev.Slot, out var itemUid, inventory);

        // attempt to perform some interaction
        if (held != null && itemUid != null)
        {
            _interactionSystem.InteractUsing(actor, held.Value, itemUid.Value,
                Transform(itemUid.Value).Coordinates);
            return;
        }

        // unequip the item.
        if (itemUid != null)
        {
            if (!TryUnequip(actor, ev.Slot, out var item, predicted: true, inventory: inventory, checkDoafter: true, triggerHandContact: true))
                return;

            _handsSystem.PickupOrDrop(actor, item.Value);
            return;
        }

        // finally, just try to equip the held item.
        if (held == null)
            return;

        // before we drop the item, check that it can be equipped in the first place.
        if (!CanEquip(actor, held.Value, ev.Slot, out var reason))
        {
            _popup.PopupCursor(Loc.GetString(reason), actor);
            return;
        }

        if (!_handsSystem.CanDropHeld(actor, hands.ActiveHandId!, checkActionBlocker: false))
            return;

        RaiseLocalEvent(held.Value, new HandDeselectedEvent(actor));

        TryEquip(actor, actor, held.Value, ev.Slot, predicted: true, inventory: inventory, force: true, checkDoafter: true, triggerHandContact: true);
    }

    public bool TryEquip(EntityUid uid, EntityUid itemUid, string slot, bool silent = false, bool force = false, bool predicted = false,
        InventoryComponent? inventory = null, ClothingComponent? clothing = null, bool checkDoafter = false, bool triggerHandContact = false) =>
        TryEquip(uid, uid, itemUid, slot, silent, force, predicted, inventory, clothing, checkDoafter, triggerHandContact);

    public bool TryEquip(EntityUid actor, EntityUid target, EntityUid itemUid, string slot, bool silent = false, bool force = false, bool predicted = false,
        InventoryComponent? inventory = null, ClothingComponent? clothing = null, bool checkDoafter = false, bool triggerHandContact = false)
    {
        if (!Resolve(target, ref inventory, false))
        {
            if (!silent)
                _popup.PopupCursor(Loc.GetString("inventory-component-can-equip-cannot"), actor);
            return false;
        }

        // Not required to have, since pockets can take any item.
        // CanEquip will still check, so we don't have to worry about it.
        Resolve(itemUid, ref clothing, false);

        if (!TryGetSlotContainer(target, slot, out var slotContainer, out var slotDefinition, inventory))
        {
            if (!silent)
                _popup.PopupCursor(Loc.GetString("inventory-component-can-equip-cannot"), actor);
            return false;
        }

        if (!force && !CanEquip(actor, target, itemUid, slot, out var reason, slotDefinition, inventory, clothing, containerSlot: slotContainer))
        {
            if (!silent)
                _popup.PopupCursor(Loc.GetString(reason), actor);
            return false;
        }

        if (checkDoafter &&
            clothing != null &&
            clothing.EquipDelay > TimeSpan.Zero &&
            (clothing.Slots & slotDefinition.SlotFlags) != 0)
        {
            var args = new DoAfterArgs(
                EntityManager,
                actor,
                clothing.EquipDelay,
                new ClothingEquipDoAfterEvent(slot),
                itemUid,
                target,
                itemUid)
            {
                BreakOnMove = !clothing.EquipWhileMoving,
                NeedHand = true,
            };

            _doAfter.TryStartDoAfter(args);
            return false;
        }

        // give other systems a chance to do stuff before equipping
        var beforeGettingEquippedEvent = new BeforeGettingEquippedEvent(actor, target, itemUid, slotDefinition);
        var beforeEquipEvent = new BeforeEquipEvent(actor, target, itemUid, slotDefinition);

        RaiseLocalEvent(itemUid, beforeGettingEquippedEvent);
        RaiseLocalEvent(target, beforeEquipEvent);

        // actually equip the item
        if (!_containerSystem.Insert(itemUid, slotContainer))
        {
            if (!silent)
                _popup.PopupCursor(Loc.GetString("inventory-component-can-unequip-cannot"), actor);
            return false;
        }

        if (!silent && clothing != null)
        {
            _audio.PlayPredicted(clothing.EquipSound, target, actor);
        }

        // If new gloves are equipped, trigger OnContactInteraction for held items
        if (triggerHandContact && !((slotDefinition.SlotFlags & SlotFlags.GLOVES) == 0))
            TriggerHandContactInteraction(target);

        _movementSpeed.RefreshMovementSpeedModifiers(target);

        return true;
    }

    public bool CanAccess(EntityUid actor, EntityUid target, EntityUid itemUid)
    {
        // if the item is something like a hardsuit helmet, it may be contained within the hardsuit.
        // in that case, we check accesibility for the owner-entity instead.
        if (TryComp(itemUid, out AttachedClothingComponent? attachedComp))
            itemUid = attachedComp.AttachedUid;

        // Can the actor reach the target?
        if (actor != target && !(_interactionSystem.InRangeUnobstructed(actor, target) && _containerSystem.IsInSameOrParentContainer(actor, target)))
            return false;

        // Can the actor reach the item?
        if (_interactionSystem.InRangeAndAccessible(actor, itemUid))
            return true;

        // Is the actor currently stripping the target? Here we could check if the actor has the stripping UI open, but
        // that requires server/client specific code.
        // Uhhh TODO, fix this. This doesn't even fucking check if the target item is IN the targets inventory.
        return actor != target &&
            HasComp<StrippableComponent>(target) &&
            HasComp<StrippingComponent>(actor) &&
            HasComp<HandsComponent>(actor);
    }

    /// <summary>
    /// Checks whether the entity can equip the item.
    /// </summary>
    /// <param name="uid">The entity equipping the item.</param>
    /// <param name="itemUid">The item being equipped.</param>
    /// <param name="slot">The slot into which the item is being equipped.</param>
    /// <param name="reason">The reason the equipping check failed.</param>
    /// <param name="slotDefinition">The definition of the slot.</param>
    /// <param name="inventory">The target's inventory component.</param>
    /// <param name="clothing">The item's clothing component.</param>
    /// <param name="item">The item's component.</param>
    /// <param name="containerSlot">The container for the slot into which the item is being equipped.</param>
    /// <param name="assumeEmpty">If true, checks whether the entity could be inserted if the container were empty.</param>
    /// <returns>Whether the item can be equipped.</returns>
    public bool CanEquip(EntityUid uid, EntityUid itemUid, string slot, [NotNullWhen(false)] out string? reason,
        SlotDefinition? slotDefinition = null, InventoryComponent? inventory = null,
        ClothingComponent? clothing = null, ItemComponent? item = null, ContainerSlot? containerSlot = null, bool assumeEmpty = false) =>
        CanEquip(uid, uid, itemUid, slot, out reason, slotDefinition, inventory, clothing, item, containerSlot, assumeEmpty);

    /// <summary>
    /// Checks whether the actor can equip an item on the target.
    /// </summary>
    /// <param name="actor">The entity equipping the item.</param>
    /// <param name="target">The entity on which the item is being equipped.</param>
    /// <param name="itemUid">The item being equipped.</param>
    /// <param name="slot">The slot into which the item is being equipped.</param>
    /// <param name="reason">The reason the equipping check failed.</param>
    /// <param name="slotDefinition">The definition of the slot.</param>
    /// <param name="inventory">The target's inventory component.</param>
    /// <param name="clothing">The item's clothing component.</param>
    /// <param name="item">The item's component.</param>
    /// <param name="containerSlot">The container for the slot into which the item is being equipped.</param>
    /// <param name="assumeEmpty">If true, checks whether the entity could be inserted if the container were empty.</param>
    /// <returns>Whether the item can be equipped.</returns>
    public bool CanEquip(EntityUid actor, EntityUid target, EntityUid itemUid, string slot, [NotNullWhen(false)] out string? reason, SlotDefinition? slotDefinition = null,
        InventoryComponent? inventory = null, ClothingComponent? clothing = null, ItemComponent? item = null, ContainerSlot? containerSlot = null, bool assumeEmpty = false)
    {
        reason = "inventory-component-can-equip-cannot";
        if (!Resolve(target, ref inventory, false))
            return false;

        Resolve(itemUid, ref clothing, ref item, false);

        if ((containerSlot == null || slotDefinition == null) && !TryGetSlotContainer(target, slot, out containerSlot, out slotDefinition, inventory: inventory))
            return false;

        if (_containerSystem.TryGetContainingContainer(itemUid, out var container) && !_containerSystem.CanRemove(itemUid, container))
            return false;

        if (!_containerSystem.CanInsert(itemUid, containerSlot, assumeEmpty))
            return false;

        DebugTools.Assert(slotDefinition.Name == slot);
        if (slotDefinition.DependsOn != null)
        {
            if (!TryGetSlotEntity(target, slotDefinition.DependsOn, out EntityUid? slotEntity, inventory))
                return false;

            if (slotDefinition.DependsOnComponents is { } componentRegistry)
            {
                foreach (var (_, entry) in componentRegistry)
                {
                    if (!HasComp(slotEntity, entry.Component.GetType()))
                        return false;

                    if (TryComp<AllowSuitStorageComponent>(slotEntity, out var comp) &&
                        _whitelistSystem.IsWhitelistFailOrNull(comp.Whitelist, itemUid))
                        return false;
                }
            }
        }

        var fittingInPocket = slotDefinition.SlotFlags.HasFlag(SlotFlags.POCKET) &&
                              item != null &&
                              _item.GetSizePrototype(item.Size) <= _item.GetSizePrototype(PocketableItemSize);
        if (clothing == null && !fittingInPocket
            || clothing != null && !clothing.Slots.HasFlag(slotDefinition.SlotFlags) && !fittingInPocket)
        {
            reason = "inventory-component-can-equip-does-not-fit";
            return false;
        }

        if (!CanAccess(actor, target, itemUid))
        {
            reason = "interaction-system-user-interaction-cannot-reach";
            return false;
        }

        if (_whitelistSystem.IsWhitelistFail(slotDefinition.Whitelist, itemUid) ||
            _whitelistSystem.IsWhitelistPass(slotDefinition.Blacklist, itemUid))
        {
            reason = "inventory-component-can-equip-does-not-fit";
            return false;
        }

        var attemptEvent = new IsEquippingAttemptEvent(actor, target, itemUid, slotDefinition);
        RaiseLocalEvent(actor, attemptEvent, true);

        if (attemptEvent.Cancelled)
        {
            reason = attemptEvent.Reason ?? reason;
            return false;
        }

        var targetAttemptEvent = new IsEquippingTargetAttemptEvent(actor, target, itemUid, slotDefinition);
        RaiseLocalEvent(target, targetAttemptEvent, true);

        if (targetAttemptEvent.Cancelled)
        {
            reason = targetAttemptEvent.Reason ?? reason;
            return false;
        }

        var itemAttemptEvent = new BeingEquippedAttemptEvent(actor, target, itemUid, slotDefinition);
        RaiseLocalEvent(itemUid, itemAttemptEvent, true);
        if (itemAttemptEvent.Cancelled)
        {
            reason = itemAttemptEvent.Reason ?? reason;
            return false;
        }
        return true;
    }

    public bool TryUnequip(
        EntityUid uid,
        string slot,
        bool silent = false,
        bool force = false,
        bool predicted = false,
        InventoryComponent? inventory = null,
        ClothingComponent? clothing = null,
        bool reparent = true,
        bool checkDoafter = false,
        bool triggerHandContact = false)
    {
        return TryUnequip(uid, uid, slot, silent, force, predicted, inventory, clothing, reparent, checkDoafter, triggerHandContact);
    }

    public bool TryUnequip(
        EntityUid actor,
        EntityUid target,
        string slot,
        bool silent = false,
        bool force = false,
        bool predicted = false,
        InventoryComponent? inventory = null,
        ClothingComponent? clothing = null,
        bool reparent = true,
        bool checkDoafter = false,
        bool triggerHandContact = false)
    {
        return TryUnequip(actor, target, slot, out _, silent, force, predicted, inventory, clothing, reparent, checkDoafter, triggerHandContact);
    }

    public bool TryUnequip(
        EntityUid uid,
        string slot,
        [NotNullWhen(true)] out EntityUid? removedItem,
        bool silent = false,
        bool force = false,
        bool predicted = false,
        InventoryComponent? inventory = null,
        ClothingComponent? clothing = null,
        bool reparent = true,
        bool checkDoafter = false,
        bool triggerHandContact = false)
    {
        return TryUnequip(uid, uid, slot, out removedItem, silent, force, predicted, inventory, clothing, reparent, checkDoafter, triggerHandContact);
    }

    public bool TryUnequip(
        EntityUid actor,
        EntityUid target,
        string slot,
        [NotNullWhen(true)] out EntityUid? removedItem,
        bool silent = false,
        bool force = false,
        bool predicted = false,
        InventoryComponent? inventory = null,
        ClothingComponent? clothing = null,
        bool reparent = true,
        bool checkDoafter = false,
        bool triggerHandContact = false)
    {
        return TryUnequip(actor, target, slot, out removedItem, out _, silent, force, predicted,
            inventory, clothing, reparent, checkDoafter, triggerHandContact);
    }

    public bool TryUnequip(
        EntityUid actor,
        EntityUid target,
        string slot,
        [NotNullWhen(true)] out EntityUid? removedItem,
        out bool doAfterStarted,
        bool silent = false,
        bool force = false,
        bool predicted = false,
        InventoryComponent? inventory = null,
        ClothingComponent? clothing = null,
        bool reparent = true,
        bool checkDoafter = false,
        bool triggerHandContact = false)
    {
        var itemsDropped = 0;
        return TryUnequip(actor, target, slot, out removedItem, out doAfterStarted, ref itemsDropped,
            silent, force, predicted, inventory, clothing, reparent, checkDoafter, triggerHandContact);
    }

    private bool TryUnequip(
        EntityUid actor,
        EntityUid target,
        string slot,
        [NotNullWhen(true)] out EntityUid? removedItem,
        out bool doAfterStarted,
        ref int itemsDropped,
        bool silent = false,
        bool force = false,
        bool predicted = false,
        InventoryComponent? inventory = null,
        ClothingComponent? clothing = null,
        bool reparent = true,
        bool checkDoafter = false,
        bool triggerHandContact = false)
    {
        removedItem = null;
        doAfterStarted = false;

        if (TerminatingOrDeleted(target))
            return false;

        if (!Resolve(target, ref inventory, false))
        {
            if (!silent)
                _popup.PopupCursor(Loc.GetString("inventory-component-can-unequip-cannot"), actor);
            return false;
        }

        if (!TryGetSlotContainer(target, slot, out var slotContainer, out var slotDefinition, inventory))
        {
            if (!silent)
                _popup.PopupCursor(Loc.GetString("inventory-component-can-unequip-cannot"), actor);
            return false;
        }

        removedItem = slotContainer.ContainedEntity;

        if (!removedItem.HasValue || TerminatingOrDeleted(removedItem.Value))
            return false;

        if (!force && !CanUnequip(actor, target, slot, out var reason, slotContainer, slotDefinition, inventory))
        {
            if (!silent)
                _popup.PopupCursor(Loc.GetString(reason), actor);
            return false;
        }

        //we need to do this to make sure we are 100% removing this entity, since we are now dropping dependant slots
        if (!force && !_containerSystem.CanRemove(removedItem.Value, slotContainer))
            return false;

        if (checkDoafter &&
            Resolve(removedItem.Value, ref clothing, false) &&
            (clothing.Slots & slotDefinition.SlotFlags) != 0 &&
            clothing.UnequipDelay > TimeSpan.Zero)
        {
            var args = new DoAfterArgs(
                EntityManager,
                actor,
                clothing.UnequipDelay,
                new ClothingUnequipDoAfterEvent(slot),
                removedItem.Value,
                target,
                removedItem.Value)
            {
                BreakOnMove = !clothing.EquipWhileMoving,
                NeedHand = true,
            };

            doAfterStarted = _doAfter.TryStartDoAfter(args);
            return false;
        }

        // give other systems a chance do stuff before unequipping
        var beforeGettingUnequippedEvent = new BeforeGettingUnequippedEvent(actor, target, removedItem.Value, slotDefinition);
        var beforeUnequipEvent = new BeforeUnequipEvent(actor, target, removedItem.Value, slotDefinition);

        RaiseLocalEvent(removedItem.Value, beforeGettingUnequippedEvent);
        RaiseLocalEvent(target, beforeUnequipEvent);

        // actually unequip the item
        if (!_containerSystem.Remove(removedItem.Value, slotContainer, force: force, reparent: reparent))
            return false;

        // this is in order to keep track of whether this is the first instance of a recursion call
        var firstRun = itemsDropped == 0;
        ++itemsDropped;

        // TODO: This is not being checked at the moment if we remove clothing by any other means than TryUnequip, for example when deleting the item or teleporting it away.
        // But checking this in a EntGotRemovedFromContainerMessage subscription is fundamentally incompatible with the current prediction API for popups and audio since we don't have a user.
        foreach (var slotDef in inventory.Slots)
        {
            if (slotDef != slotDefinition && slotDef.DependsOn == slotDefinition.Name)
            {
                //this recursive call might be risky
                TryUnequip(actor, target, slotDef.Name, out _, out _, ref itemsDropped, true, true, predicted, inventory, reparent: reparent);
            }
        }

        // we check if any items were dropped, and make a popup if they were.
        // the reason we check for > 1 is because the first item is always the one we are trying to unequip,
        // whereas we only want to notify for extra dropped items.
        if (!silent && firstRun && itemsDropped > 1)
            _popup.PopupEntity(Loc.GetString("inventory-component-dropped-from-unequip", ("items", itemsDropped - 1)), target, target);

        // TODO: Inventory needs a hot cleanup hoo boy
        // Check if something else (AKA toggleable) dumped it into a container.
        if (!_containerSystem.IsEntityInContainer(removedItem.Value))
            _transform.DropNextTo(removedItem.Value, target);

        if (!silent && Resolve(removedItem.Value, ref clothing, false) && clothing.UnequipSound != null)
        {
            _audio.PlayPredicted(clothing.UnequipSound, target, actor);
        }

        // If gloves are unequipped, OnContactInteraction should trigger for held items
        if (triggerHandContact && !((slotDefinition.SlotFlags & SlotFlags.GLOVES) == 0))
            TriggerHandContactInteraction(target);

        _movementSpeed.RefreshMovementSpeedModifiers(target);

        return true;
    }

    private void ForceUnequip(EntityUid owner, EntityUid item)
    {
        if (_containerSystem.TryGetContainingContainer(item, out var container))
            _containerSystem.Remove(item, container, force: true);
    }

    public bool CanUnequip(EntityUid uid, string slot, [NotNullWhen(false)] out string? reason,
        ContainerSlot? containerSlot = null, SlotDefinition? slotDefinition = null,
        InventoryComponent? inventory = null) =>
        CanUnequip(uid, uid, slot, out reason, containerSlot, slotDefinition, inventory);

    public bool CanUnequip(EntityUid actor, EntityUid target, string slot, [NotNullWhen(false)] out string? reason, ContainerSlot? containerSlot = null, SlotDefinition? slotDefinition = null, InventoryComponent? inventory = null)
    {
        reason = "inventory-component-can-unequip-cannot";
        if (!Resolve(target, ref inventory, false))
            return false;

        if ((containerSlot == null || slotDefinition == null) && !TryGetSlotContainer(target, slot, out containerSlot, out slotDefinition, inventory))
            return false;

        if (containerSlot.ContainedEntity is not { } itemUid)
            return false;

        if (!_containerSystem.CanRemove(itemUid, containerSlot))
            return false;

        // make sure the user can actually reach the target
        if (!CanAccess(actor, target, itemUid))
        {
            reason = "interaction-system-user-interaction-cannot-reach";
            return false;
        }

        var attemptEvent = new IsUnequippingAttemptEvent(actor, target, itemUid, slotDefinition);
        RaiseLocalEvent(actor, attemptEvent, true);

        if (attemptEvent.Cancelled)
        {
            reason = attemptEvent.Reason ?? reason;
            return false;
        }

        var targetAttemptEvent = new IsUnequippingTargetAttemptEvent(actor, target, itemUid, slotDefinition);
        RaiseLocalEvent(target, targetAttemptEvent, true);

        if (targetAttemptEvent.Cancelled)
        {
            reason = targetAttemptEvent.Reason ?? reason;
            return false;
        }

        var itemAttemptEvent = new BeingUnequippedAttemptEvent(actor, target, itemUid, slotDefinition);
        RaiseLocalEvent(itemUid, itemAttemptEvent, true);
        if (itemAttemptEvent.Cancelled)
        {
            reason = itemAttemptEvent.Reason ?? reason;
            return false;
        }

        return true;
    }

    /// <summary>
    /// Try to unequip all held and worn items.
    /// </summary>
    /// <param name="ent">The inventory's owner.</param>
    /// <param name="forceUnequip">Whether to force unequipping all items, no matter what.</param>
    /// <returns>Successfully unequipped items. This value attempts to include every single unequipped item.</returns>
    public HashSet<EntityUid> TryUnequipAll(Entity<InventoryComponent?> ent, bool forceUnequip = true)
    {
        var unequippedItems = new HashSet<EntityUid>();

        if (!Resolve(ent.Owner, ref ent.Comp, false))
        {
            return unequippedItems;
        }

        var inventoryItems = new Queue<EntityUid>(GetHandOrInventoryEntities(ent.Owner));

        foreach (var heldItem in _handsSystem.EnumerateHeld(ent.Owner))
        {
            if (_handsSystem.TryDrop(ent.Owner, heldItem, checkActionBlocker: false))
            {
                unequippedItems.Add(heldItem);
            }
        }

        while (inventoryItems.TryDequeue(out var item))
        {
            if (TryGetContainingSlot(item, out var itemSlot))
            {
                if (HasItemsInDependentSlots((ent, ent.Comp), itemSlot.Name))
                {
                    inventoryItems.Enqueue(item);
                    continue;
                }

                if (!TryUnequip(ent, ent, itemSlot.Name, force: forceUnequip, silent: true))
                {
                    ForceUnequip(ent.Owner, item);
                }
            }
            else
            {
                ForceUnequip(ent.Owner, item);
            }

            unequippedItems.Add(item);
        }

        return unequippedItems;
    }

    /// <summary>
    /// Try to unequip all held and worn items, then scatter or throw them around the entity.
    /// </summary>
    /// <param name="ent">The entity unequipping the items.</param>
    /// <param name="scatterItems">Whether to instantly scatter items around <see cref="ent"/>,
    /// preventing them from being all in the same exact position in the next tick.</param>
    /// <param name="throwItems">Whether to throw items in random directions close to <see cref="ent"/>.</param>
    /// <param name="maxThrowForce">If <see cref="throwItems"/> is true, the maximum force applied to thrown items.</param>
    /// <param name="throwDirection">If <see cref="throwItems"/> is true, The direction in which to throw the
    /// items.</param>
    /// <param name="throwCone">If <see cref="throwDirection"/> is defined, the full spread angle of thrown
    /// items.</param>
    /// <param name="forceUnequip"> Whether to force unequipping the items no matter what.</param>
    /// <returns> All successfully unequipped items.</returns>
    public HashSet<EntityUid> TryUnequipAllAndThrow(Entity<InventoryComponent?, HandsComponent?> ent,
        bool scatterItems = false,
        bool throwItems = false,
        float maxThrowForce = 1f,
        Vector2? throwDirection = null,
        Angle throwCone = default,
        bool forceUnequip = true)
    {
        var unequippedItems = TryUnequipAll(ent, forceUnequip);

        maxThrowForce = throwItems ? maxThrowForce : 0.0f;

        _throwingSystem.TryThrowManyRandom(unequippedItems,
            throwDirection,
            throwCone,
            maxThrowForce,
            scatterItems);

        return unequippedItems;
    }

    private void OnBeingGibbed(Entity<InventoryComponent> ent, ref BeingGibbedEvent args)
    {
        var unequippedInventory = TryUnequipAll(ent.Owner);
        args.Giblets.UnionWith(unequippedInventory);
    }

    public bool TryGetSlotEntity(EntityUid uid, string slot, [NotNullWhen(true)] out EntityUid? entityUid, InventoryComponent? inventoryComponent = null, ContainerManagerComponent? containerManagerComponent = null)
    {
        entityUid = null;
        if (!Resolve(uid, ref inventoryComponent, ref containerManagerComponent, false)
            || !TryGetSlotContainer(uid, slot, out var container, out _, inventoryComponent, containerManagerComponent))
            return false;

        entityUid = container.ContainedEntity;
        return entityUid != null;
    }

    public void TriggerHandContactInteraction(EntityUid uid)
    {
        foreach (var item in _handsSystem.EnumerateHeld(uid))
        {
            _interactionSystem.DoContactInteraction(uid, item);
        }
    }
}
