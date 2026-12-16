using System.Linq;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Destructible;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Mech;
using Content.Shared.Mech.Components;
using Content.Shared.Mech.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Events;
using Content.Shared.Power.EntitySystems;
using Content.Shared.PowerCell;
using Content.Shared.PowerCell.Components;
using Content.Shared.Repairable;
using Content.Shared.Vehicle;
using Robust.Server.GameObjects;

namespace Content.Server.Mech.Systems;

/// <inheritdoc/>
public sealed partial class ServerMechSystem : MechSystem
{
    [Dependency] private ContainerAirSystem _containerAir = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private SharedBatterySystem _battery = default!;
    [Dependency] private PowerCellSystem _powerCell = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private DestructibleSystem _destructible = default!;

    [SubscribeLocalEvent]
    private void OnMapInit(EntityUid uid, MechComponent component, MapInitEvent args)
    {
        Vehicle.RefreshCanRun(uid);
    }

    [SubscribeLocalEvent]
    private void OnMechMoveInput(Entity<MechComponent> ent, ref MoveInputEvent args)
    {
        UpdateMovementPowerDraw(ent.Owner);
    }

    [SubscribeLocalEvent]
    private void OnMechCanMoveUpdated(Entity<MechComponent> ent, ref CanMoveUpdatedEvent args)
    {
        UpdateMovementPowerDraw(ent.Owner);
    }

    [SubscribeLocalEvent]
    private void OnMechOperatorSet(Entity<MechComponent> ent, ref VehicleOperatorSetEvent args)
    {
        UpdateMovementPowerDraw(ent.Owner);
    }

    private void UpdateMovementPowerDraw(EntityUid uid)
    {
        if (!TryComp<PowerCellDrawComponent>(uid, out var draw))
            return;

        var enabled = TryComp<InputMoverComponent>(uid, out var mover) &&
                      mover is { HasDirectionalMovement: true, CanMove: true } &&
                      Vehicle.GetOperatorOrNull(uid) is { } operatorUid &&
                      TryComp<InputMoverComponent>(operatorUid, out var operatorMover) &&
                      operatorMover.CanMove;

        if (draw.Enabled == enabled)
            return;

        _powerCell.SetDrawEnabled(uid, enabled);
    }

    [SubscribeLocalEvent]
    private void OnRemoveEquipmentMessage(EntityUid uid, MechComponent component, MechEquipmentRemoveMessage args)
    {
        var equip = GetEntity(args.Equipment);

        if (!Exists(equip) || Deleted(equip))
            return;

        if (!component.EquipmentContainer.ContainedEntities.Contains(equip))
            return;

        RemoveEquipment(uid, equip, component);
    }

    [SubscribeLocalEvent]
    private void RelayGrabberUiMessage(Entity<MechComponent> ent, ref MechGrabberEjectMessage args)
    {
        ReceiveEquipmentUiMessages(ent.Comp, args);
    }

    [SubscribeLocalEvent]
    private void RelaySoundboardUiMessage(Entity<MechComponent> ent, ref MechSoundboardPlayMessage args)
    {
        ReceiveEquipmentUiMessages(ent.Comp, args);
    }

    public override void UpdateUserInterface(EntityUid uid, MechComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return;

        base.UpdateUserInterface(uid, component);

        var ev = new MechEquipmentUiStateReadyEvent();
        foreach (var ent in component.EquipmentContainer.ContainedEntities)
        {
            RaiseLocalEvent(ent, ev);
        }

        var (batteryCharge, batteryMaxCharge) = _battery.GetCharge(uid);
        var integrity = GetMechIntegrity(uid);

        var state = new MechBoundUiState
        {
            EquipmentStates = ev.States,
            Battery = new MechBatteryUiState(batteryCharge, batteryMaxCharge),
            Integrity = integrity
        };

        _ui.SetUiState(uid, MechUiKey.Key, state);
    }

    private float GetMechIntegrity(EntityUid uid)
    {
        if (!TryComp<DamageableComponent>(uid, out var damageable) ||
            !_destructible.TryGetDestroyedAt(uid, out var destroyedAt) ||
            destroyedAt.Value <= FixedPoint2.Zero)
            return 1f;

        var damage = _damageable.GetTotalDamage((uid, damageable));
        return Math.Clamp(1f - (damage / destroyedAt.Value).Float(), 0f, 1f);
    }

    public override void BreakMech(EntityUid uid, MechComponent? component = null)
    {
        base.BreakMech(uid, component);

        _ui.CloseUi(uid, MechUiKey.Key);
        _ui.CloseUi(uid, MechUiKey.EquipmentRadial);
    }

    [SubscribeLocalEvent]
    private void OnRepaired(Entity<MechComponent> ent, ref RepairedEvent args)
    {
        if (TryComp<DestructibleComponent>(ent.Owner, out var destructible) && destructible.IsBroken)
            return;

        SetMechState(ent, MechState.Normal);
    }

    [SubscribeLocalEvent]
    private void OnGetFilterAir(Entity<MechComponent> ent, ref GetFilterAirEvent args)
    {
        if (args.Air != null || !_containerAir.TryGetAirtightAir(ent.Owner, out var air))
            return;

        args.Air = air;
    }
}
