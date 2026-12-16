using System.Linq;
using Content.Shared.Actions;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage.Systems;
using Content.Shared.Destructible;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Components;
using Content.Shared.Mech.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Events;
using Content.Shared.Popups;
using Content.Shared.Power;
using Content.Shared.Power.EntitySystems;
using Content.Shared.PowerCell;
using Content.Shared.PowerCell.Components;
using Content.Shared.Storage.Components;
using Content.Shared.Tools;
using Content.Shared.Tools.Components;
using Content.Shared.Tools.Systems;
using Content.Shared.Vehicle;
using Content.Shared.Vehicle.Components;
using Content.Shared.Vehicle.Systems;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Melee;
using Content.Shared.Whitelist;
using Content.Shared.Wires;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Collections;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared.Mech.Systems;

/// <summary>
/// Handles all of the interactions, UI handling, and items shennanigans for <see cref="MechComponent"/>
/// </summary>
public abstract partial class MechSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedUserInterfaceSystem _userInterface = default!;
    [Dependency] private SharedBatterySystem _battery = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private PowerCellSystem _powerCell = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedToolSystem _toolSystem = default!;
    [Dependency] protected VehicleSystem Vehicle = default!;
    [Dependency] private EntityWhitelistSystem _whitelistSystem = default!;

    private static readonly ProtoId<ToolQualityPrototype> PryingQuality = "Prying";

    [SubscribeLocalEvent]
    private void OnMechCanMoveEvent(Entity<MechComponent> ent, ref VehicleCanRunEvent args)
    {
        if (ent.Comp.State == MechState.Broken || _battery.GetCharge(ent.Owner).Charge <= 0)
            args.CanRun = false;
    }

    [SubscribeLocalEvent]
    private void OnMechMoveInput(Entity<MechComponent> ent, ref MoveInputEvent args)
    {
        UpdateMovementPowerDraw(ent);
    }

    [SubscribeLocalEvent]
    private void OnMechCanMoveUpdated(Entity<MechComponent> ent, ref CanMoveUpdatedEvent args)
    {
        UpdateMovementPowerDraw(ent);
    }

    [SubscribeLocalEvent]
    private void OnPowerCellChanged(Entity<MechComponent> ent, ref PowerCellChangedEvent args)
    {
        UpdateMechBatteryState(ent.Owner, ent.Comp);
    }

    [SubscribeLocalEvent]
    private void OnBatteryStateChanged(Entity<MechComponent> ent, ref BatteryStateChangedEvent args)
    {
        UpdateMechBatteryState(ent.Owner, ent.Comp);
    }

    [SubscribeLocalEvent]
    private void OnBatteryChargeChanged(Entity<PowerCellSlotComponent> ent, ref ChargeChangedEvent args)
    {
        if (!TryComp<MechComponent>(ent.Owner, out var mech))
            return;

        UpdateMechBatteryState(ent.Owner, mech);
    }

    [SubscribeLocalEvent]
    private void OnItemSlotInsertAttempt(Entity<MechComponent> mech, ref ItemSlotInsertAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        if (!TryComp<PowerCellSlotComponent>(mech, out var cellSlotComp) ||
            !TryComp<WiresPanelComponent>(mech, out var panelComp))
            return;

        if (!_itemSlots.TryGetSlot(mech.Owner, cellSlotComp.CellSlotId, out var cellSlot) || cellSlot != args.Slot)
            return;

        if (args.User == mech.Owner || args.User != null && !panelComp.Open)
            args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnInteractUsing(Entity<MechComponent> mech, ref InteractUsingEvent args)
    {
        if (TryComp<WiresPanelComponent>(mech, out var panel) && !panel.Open)
            return;

        if (!_toolSystem.HasQuality(args.Used, PryingQuality) ||
            !TryComp<PowerCellSlotComponent>(mech, out var cellSlotComp) ||
            !_powerCell.HasBattery((mech.Owner, cellSlotComp)))
            return;

        var doAfterEventArgs = new DoAfterArgs(EntityManager, args.User, mech.Comp.BatteryRemovalDelay,
            new RemoveBatteryEvent(), mech, target: mech, used: args.Used)
        {
            BreakOnMove = true
        };

        _doAfter.TryStartDoAfter(doAfterEventArgs);
    }

    [SubscribeLocalEvent]
    private void OnRemoveBattery(Entity<MechComponent> mech, ref RemoveBatteryEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = RemoveBattery(mech);
    }

    private void UpdateMechBatteryState(EntityUid uid, MechComponent mech)
    {
        Vehicle.RefreshCanRun(uid);
        UpdateUserInterface(uid, mech);
    }

    [SubscribeLocalEvent]
    private void OnToolUseAttempt(Entity<VehicleOperatorComponent> ent, ref ToolUserAttemptUseEvent args)
    {
        if (ent.Comp.Vehicle is { } vehicle && args.Target == vehicle)
            args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnDamageChanged(Entity<MechComponent> ent, ref DamageChangedEvent args)
    {
        UpdateUserInterface(ent.Owner, ent.Comp);
    }

    [SubscribeLocalEvent]
    private void OnEjectPilotEvent(EntityUid uid, MechComponent component, MechEjectPilotEvent args)
    {
        if (args.Handled)
            return;
        args.Handled = true;
        Vehicle.TryExit(uid);
    }

    [SubscribeLocalEvent]
    private void OnOpenUi(EntityUid uid, MechComponent component, MechOpenUiEvent args)
    {
        args.Handled = true;
        ToggleMechUi(uid, component);
    }

    [SubscribeLocalEvent]
    private void OnAlternativeVerb(EntityUid uid, MechComponent component, GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess ||
            !args.CanInteract ||
            component.State == MechState.Broken ||
            Vehicle.HasOperator(uid))
            return;

        var openUiVerb = new AlternativeVerb
        {
            Act = () => ToggleMechUi(uid, component, args.User),
            Text = Loc.GetString("mech-ui-open-verb")
        };

        args.Verbs.Add(openUiVerb);
    }

    [SubscribeLocalEvent]
    private void RelayInteractionEvent(EntityUid uid, MechComponent component, UserActivateInWorldEvent args)
    {
        if (!Vehicle.HasOperator(uid))
            return;

        // TODO why is this being blocked?
        if (!_timing.IsFirstTimePredicted)
            return;

        if (component.CurrentSelectedEquipment != null)
        {
            RaiseLocalEvent(component.CurrentSelectedEquipment.Value, args);
        }
    }

    [SubscribeLocalEvent]
    private void OnStartup(EntityUid uid, MechComponent component, ComponentStartup args)
    {
        component.EquipmentContainer = _container.EnsureContainer<Container>(uid, component.EquipmentContainerId);
        UpdateAppearance(uid, component);
    }

    [SubscribeLocalEvent]
    private void OnBreakage(Entity<MechComponent> ent, ref BreakageEventArgs args)
    {
        BreakMech(ent.Owner, ent.Comp);
    }

    [SubscribeLocalEvent]
    private void OnDestruction(Entity<MechComponent> ent, ref DestructionEventArgs args)
    {
        if (ent.Comp.State != MechState.Broken)
            BreakMech(ent.Owner, ent.Comp);
        else
            EjectMechContents(ent);
    }

    private void EjectMechContents(Entity<MechComponent> ent)
    {
        Vehicle.TryExit(ent.Owner);
        RemoveBattery(ent.Owner);
        var equipment = new List<EntityUid>(ent.Comp.EquipmentContainer.ContainedEntities);
        foreach (var equipmentEntity in equipment)
        {
            RemoveEquipment(ent.Owner, equipmentEntity, ent.Comp, forced: true);
        }
    }

    protected void SetMechState(Entity<MechComponent> ent, MechState state)
    {
        if (ent.Comp.State == state)
            return;

        ent.Comp.State = state;

        Dirty(ent);
        UpdateAppearance(ent.Owner, ent.Comp);
        Vehicle.RefreshCanRun(ent.Owner);
    }

    [SubscribeLocalEvent]
    private void OnEntityStorageDump(Entity<MechComponent> entity, ref EntityStorageIntoContainerAttemptEvent args)
    {
        // There's no reason we should dump into /any/ of the mech's containers.
        args.Cancelled = true;
    }

    private void SetupUser(EntityUid mech, EntityUid pilot, MechComponent? component = null)
    {
        if (!Resolve(mech, ref component))
            return;

        // Warning: this bypasses most normal interaction blocking components on the user, like drone laws and the like.
        var irelay = EnsureComp<InteractionRelayComponent>(pilot);
        _interaction.SetRelay(pilot, mech, irelay);

        if (_net.IsClient)
            return;

        _actions.GrantContainedActions(pilot, mech);
    }

    private void RemoveUser(EntityUid mech, EntityUid pilot)
    {
        RemComp<InteractionRelayComponent>(pilot);
        _actions.RemoveProvidedActions(pilot, mech);
    }

    private void ToggleMechUi(EntityUid uid, MechComponent? component = null, EntityUid? user = null)
    {
        if (!Resolve(uid, ref component))
            return;

        user ??= Vehicle.GetOperatorOrNull(uid);
        if (user == null)
            return;

        _userInterface.TryToggleUi(uid, MechUiKey.Key, user.Value);
        UpdateUserInterface(uid, component);
    }

    protected void ReceiveEquipmentUiMessages<T>(MechComponent component, T args) where T : MechEquipmentUiMessage
    {
        var ev = new MechEquipmentUiMessageRelayEvent(args);
        var allEquipment = new ValueList<EntityUid>(component.EquipmentContainer.ContainedEntities);
        var argEquip = GetEntity(args.Equipment);

        foreach (var equipment in allEquipment)
        {
            if (equipment != argEquip)
                continue;

            RaiseLocalEvent(equipment, ev);
            break;
        }
    }

    [SubscribeLocalEvent]
    private void OnGetMeleeWeapon(Entity<VehicleOperatorComponent> ent, ref GetMeleeWeaponEvent args)
    {
        if (args.Handled)
            return;

        if (ent.Comp.Vehicle is not { } vehicle)
            return;

        if (!TryComp<MechComponent>(vehicle, out var mech))
            return;

        var weapon = mech.CurrentSelectedEquipment ?? vehicle;
        args.Weapon = weapon;
        args.Handled = true;
    }

    private void UpdateAppearance(EntityUid uid, MechComponent? component = null,
        AppearanceComponent? appearance = null)
    {
        if (!Resolve(uid, ref component, ref appearance, false))
            return;

        _appearance.SetData(uid, MechVisuals.Open, !Vehicle.HasOperator(uid), appearance);
        _appearance.SetData(uid, MechVisuals.Broken, component.State == MechState.Broken, appearance);
    }

    [SubscribeLocalEvent]
    private void OnMechEntryAttempt(Entity<MechComponent> ent, ref ContainerVehicleEntryAttemptEvent args)
    {
        if (ent.Comp.State == MechState.Broken)
            args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnMechExitAttempt(Entity<MechComponent> ent, ref ContainerVehicleExitAttemptEvent args)
    {
        if (ent.Comp.State == MechState.Broken)
            args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnOperatorSet(Entity<MechComponent> ent, ref VehicleOperatorSetEvent args)
    {
        if (args.OldOperator is { } oldOperator)
        {
            RemoveUser(ent, oldOperator);
        }

        if (args.NewOperator is { } newOperator)
        {
            SetupUser(ent, newOperator, ent);
        }

        UpdateAppearance(ent);
        UpdateUserInterface(ent, ent);
        UpdateMovementPowerDraw(ent);

        if (args.NewOperator is not null || args.OldOperator is null)
            return;

        _userInterface.CloseUi(ent.Owner, MechUiKey.Key);
        _userInterface.CloseUi(ent.Owner, MechUiKey.EquipmentRadial);
    }

    private void UpdateMovementPowerDraw(Entity<MechComponent> ent)
    {
        if (!TryComp<PowerCellDrawComponent>(ent, out var draw))
            return;

        var enabled = TryComp<InputMoverComponent>(ent, out var mover) &&
                      mover is { HasDirectionalMovement: true, CanMove: true } &&
                      Vehicle.GetOperatorOrNull(ent.Owner) is { } operatorUid &&
                      TryComp<InputMoverComponent>(operatorUid, out var operatorMover) &&
                      operatorMover.CanMove;

        if (draw.Enabled == enabled)
            return;

        _powerCell.SetDrawEnabled(ent.Owner, enabled);
    }

    /// <summary>
    /// Handles an equipment selection request from the operator.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnRequestMechEquipmentSelect(Entity<MechComponent> ent, ref RequestMechEquipmentSelectMessage args)
    {
        if (!TryComp<VehicleOperatorComponent>(args.Actor, out var operatorComponent) ||
            operatorComponent.Vehicle is not { } mech ||
            !TryComp<MechComponent>(mech, out var mechComponent) ||
            Vehicle.GetOperatorOrNull(mech) != args.Actor)
        {
            return;
        }

        EntityUid? equipment = null;
        if (args.Equipment is { } netEquipment)
        {
            var selectedEquipment = GetEntity(netEquipment);
            if (!Exists(selectedEquipment) || !mechComponent.EquipmentContainer.ContainedEntities.Contains(selectedEquipment))
                return;

            equipment = selectedEquipment;
        }

        mechComponent.CurrentSelectedEquipment = equipment;
        Dirty(mech, mechComponent);

        var popupString = equipment != null
            ? Loc.GetString("mech-equipment-select-popup", ("item", equipment))
            : Loc.GetString("mech-equipment-select-none-popup");

        _popup.PopupEntity(popupString, mech, args.Actor);
    }
}
