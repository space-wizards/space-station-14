using System.Linq;
using Content.Shared.Mech.Components;
using Content.Shared.Mech.Equipment.Components;
using Content.Shared.PowerCell.Components;
using JetBrains.Annotations;

namespace Content.Shared.Mech.Systems;

public abstract partial class MechSystem
{
    /// <summary>
    /// Breaks the mech, removing the user and ejecting its equipment and battery.
    /// </summary>
    /// <param name="uid">The mech itself.</param>
    /// <param name="component"></param>
    [PublicAPI]
    public virtual void BreakMech(EntityUid uid, MechComponent? component = null)
    {
        if (!Resolve(uid, ref component) || component.State == MechState.Broken)
            return;

        EjectMechContents((uid, component));
        SetMechState((uid, component), MechState.Broken);
        _audio.PlayPredicted(component.BrokenSound, uid, uid);
    }

    /// <summary>
    /// Cycles through the currently selected equipment.
    /// </summary>
    /// <param name="uid">The mech itself.</param>
    /// <param name="component"></param>
    [PublicAPI]
    public void CycleEquipment(EntityUid uid, MechComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return;

        var allEquipment = component.EquipmentContainer.ContainedEntities.ToList();

        var equipmentIndex = -1;
        if (component.CurrentSelectedEquipment != null)
        {
            bool StartIndex(EntityUid u) => u == component.CurrentSelectedEquipment;
            equipmentIndex = allEquipment.FindIndex(StartIndex);
        }

        equipmentIndex++;
        component.CurrentSelectedEquipment = equipmentIndex >= allEquipment.Count
            ? null
            : allEquipment[equipmentIndex];

        var popupString = component.CurrentSelectedEquipment != null
            ? Loc.GetString("mech-equipment-select-popup", ("item", component.CurrentSelectedEquipment))
            : Loc.GetString("mech-equipment-select-none-popup");

        if (_net.IsServer)
            _popup.PopupEntity(popupString, uid);

        Dirty(uid, component);
    }

    /// <summary>
    /// Checks whether a mech can be externally serviced.
    /// </summary>
    public bool CanServiceMech(EntityUid uid, EntityUid user)
    {
        if (!Vehicle.HasOperator(uid))
            return true;

        _popup.PopupEntity(Loc.GetString("mech-cannot-modify-closed-popup"), uid, user);
        return false;
    }

    /// <summary>
    /// Inserts an equipment item into the mech.
    /// </summary>
    /// <param name="uid">The mech itself.</param>
    /// <param name="toInsert">The equipment entity to insert.</param>
    /// <param name="user">The user performing the installation.</param>
    /// <param name="component"></param>
    /// <param name="equipmentComponent"></param>
    [PublicAPI]
    public void InsertEquipment(EntityUid uid, EntityUid toInsert, EntityUid user,
        MechComponent? component = null,
        MechEquipmentComponent? equipmentComponent = null)
    {
        if (!Resolve(uid, ref component))
            return;

        if (!Resolve(toInsert, ref equipmentComponent))
            return;

        if (component.EquipmentContainer.ContainedEntities.Count >= component.MaxEquipmentAmount)
            return;

        if (_whitelistSystem.IsWhitelistFail(component.EquipmentWhitelist, toInsert))
            return;

        if (!CanServiceMech(uid, user))
            return;

        equipmentComponent.EquipmentOwner = uid;
        _container.Insert(toInsert, component.EquipmentContainer);
        var ev = new MechEquipmentInsertedEvent(uid);
        RaiseLocalEvent(toInsert, ref ev);
        UpdateUserInterface(uid, component);
    }

    /// <summary>
    /// Removes an equipment item from a mech.
    /// </summary>
    /// <param name="uid">The mech itself.</param>
    /// <param name="toRemove">The equipment entity to remove.</param>
    /// <param name="component"></param>
    /// <param name="equipmentComponent"></param>
    /// <param name="forced">
    /// Whether or not the removal can be cancelled, and if non-mech equipment should be ejected.
    /// </param>
    [PublicAPI]
    public void RemoveEquipment(EntityUid uid, EntityUid toRemove, MechComponent? component = null,
        MechEquipmentComponent? equipmentComponent = null, bool forced = false)
    {
        if (!Resolve(uid, ref component))
            return;

        // When forced, we also want to handle the possibility that the "equipment" isn't actually equipment.
        // This /shouldn't/ be possible thanks to OnEntityStorageDump, but there's been quite a few regressions
        // with entities being hardlock stuck inside mechs.
        if (!Resolve(toRemove, ref equipmentComponent) && !forced)
            return;

        if (!forced)
        {
            var attemptev = new AttemptRemoveMechEquipmentEvent();
            RaiseLocalEvent(toRemove, ref attemptev);
            if (attemptev.Cancelled)
                return;
        }

        var ev = new MechEquipmentRemovedEvent(uid);
        RaiseLocalEvent(toRemove, ref ev);

        if (component.CurrentSelectedEquipment == toRemove)
            CycleEquipment(uid, component);

        if (forced && equipmentComponent != null)
            equipmentComponent.EquipmentOwner = null;

        _container.Remove(toRemove, component.EquipmentContainer);
        UpdateUserInterface(uid, component);
    }

    /// <summary>
    /// Inserts a power cell into the mech's battery slot.
    /// </summary>
    /// <param name="uid">The mech itself.</param>
    /// <param name="toInsert">The power cell to insert.</param>
    [PublicAPI]
    public bool InsertBattery(EntityUid uid, EntityUid toInsert)
    {
        if (!HasComp<MechComponent>(uid) ||
            !TryComp<PowerCellSlotComponent>(uid, out var powerCellSlot) ||
            !_powerCell.TryGetBatteryFromEntityOrSlot(toInsert, out _))
        {
            return false;
        }

        return _itemSlots.TryInsert(uid, powerCellSlot.CellSlotId, toInsert, null);
    }

    /// <summary>
    /// Ejects the power cell from the mech's battery slot.
    /// </summary>
    /// <param name="uid">The mech itself.</param>
    [PublicAPI]
    public bool RemoveBattery(EntityUid uid)
    {
        return HasComp<MechComponent>(uid) && _powerCell.TryEjectBatteryFromSlot(uid, out _);
    }

    /// <summary>
    /// Attempts to spend energy from the mech's battery.
    /// </summary>
    /// <param name="uid">The mech itself.</param>
    /// <param name="amount">The amount of energy to spend.</param>
    /// <returns>Whether the energy was successfully spent.</returns>
    [PublicAPI]
    public bool TryUseEnergy(EntityUid uid, float amount)
    {
        return HasComp<MechComponent>(uid) && _powerCell.TryUseCharge(uid, amount);
    }

    /// <summary>
    /// Checks if the mech's battery has enough charge for the given energy cost.
    /// </summary>
    /// <param name="uid">The mech itself.</param>
    /// <param name="amount">The amount of energy to spend.</param>
    /// <returns>Whether the mech has enough charge to spend the energy.</returns>
    [PublicAPI]
    public bool CanUseEnergy(EntityUid uid, float amount)
    {
        return HasComp<MechComponent>(uid) && _powerCell.HasCharge(uid, amount);
    }

    /// <summary>
    /// Updates the mech user interface.
    /// </summary>
    /// <remarks>
    /// This is defined here so that UI updates can be accessed from shared.
    /// </remarks>
    /// <param name="uid">The mech itself.</param>
    /// <param name="component"></param>
    [PublicAPI]
    public virtual void UpdateUserInterface(EntityUid uid, MechComponent? component = null)
    {
    }
}
