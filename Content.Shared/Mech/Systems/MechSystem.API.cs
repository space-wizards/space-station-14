using System.Linq;
using Content.Shared.FixedPoint;
using Content.Shared.Mech.Components;
using Content.Shared.Mech.Equipment.Components;
using Content.Shared.PowerCell.Components;
using JetBrains.Annotations;

namespace Content.Shared.Mech.Systems;

public abstract partial class MechSystem
{
    /// <summary>
    /// Destroys the mech, removing the user and ejecting anything contained.
    /// </summary>
    /// <param name="uid">The mech itself.</param>
    /// <param name="component"></param>
    [PublicAPI]
    public virtual void BreakMech(EntityUid uid, MechComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return;

        Vehicle.TryExit(uid);
        var equipment = new List<EntityUid>(component.EquipmentContainer.ContainedEntities);
        foreach (var ent in equipment)
        {
            RemoveEquipment(uid, ent, component, forced: true);
        }

        component.Broken = true;
        UpdateAppearance(uid, component);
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
    /// Inserts an equipment item into the mech.
    /// </summary>
    /// <param name="uid">The mech itself.</param>
    /// <param name="toInsert">The equipment entity to insert.</param>
    /// <param name="component"></param>
    /// <param name="equipmentComponent"></param>
    [PublicAPI]
    public void InsertEquipment(EntityUid uid, EntityUid toInsert, MechComponent? component = null,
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
    /// <param name="component"></param>
    [PublicAPI]
    public bool InsertBattery(EntityUid uid, EntityUid toInsert, MechComponent? component = null)
    {
        if (!Resolve(uid, ref component, false) ||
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
    /// <param name="component"></param>
    [PublicAPI]
    public bool RemoveBattery(EntityUid uid, MechComponent? component = null)
    {
        return Resolve(uid, ref component) && _powerCell.TryEjectBatteryFromSlot(uid, out _);
    }

    /// <summary>
    /// Attempts to spend energy from the mech's battery.
    /// </summary>
    /// <param name="uid">The mech itself.</param>
    /// <param name="delta">The change in energy. Positive values are not supported.</param>
    /// <param name="component"></param>
    /// <returns>If the energy was successfully changed.</returns>
    [PublicAPI]
    public virtual bool TryChangeEnergy(EntityUid uid, FixedPoint2 delta, MechComponent? component = null)
    {
        if (delta > 0 || !Resolve(uid, ref component))
            return false;

        return _powerCell.TryUseCharge(uid, -delta.Float());
    }

    /// <summary>
    /// Checks if the mech's battery has enough charge for the given energy cost.
    /// </summary>
    /// <param name="uid">The mech itself.</param>
    /// <param name="delta">The change in energy.</param>
    /// <param name="component"></param>
    /// <returns>Whether the energy change can be applied.</returns>
    [PublicAPI]
    public bool CanChangeEnergy(EntityUid uid, FixedPoint2 delta, MechComponent? component = null)
    {
        if (delta > 0 || !Resolve(uid, ref component) || !_powerCell.TryGetBatteryFromSlot(uid, out _))
            return false;

        return _battery.GetCharge(uid).Charge + delta.Float() >= 0;
    }

    /// <summary>
    /// Sets the integrity of the mech.
    /// </summary>
    /// <param name="uid">The mech itself.</param>
    /// <param name="value">The value the integrity will be set at.</param>
    /// <param name="component"></param>
    [PublicAPI]
    public void SetIntegrity(EntityUid uid, FixedPoint2 value, MechComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return;

        component.Integrity = FixedPoint2.Clamp(value, 0, component.MaxIntegrity);

        if (component.Integrity <= 0)
        {
            BreakMech(uid, component);
        }
        else if (component.Broken)
        {
            component.Broken = false;
            UpdateAppearance(uid, component);
        }

        Dirty(uid, component);
        UpdateUserInterface(uid, component);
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
