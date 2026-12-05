using System.Linq;
using Content.Server.Cargo.Components;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Shared.Cargo;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Events;
using Content.Shared.DeviceLinking.Components;
using Content.Shared.Power;

namespace Content.Server.Cargo.Systems;

public sealed partial class CargoSystem
{
    [SubscribeLocalEvent]
    private void OnInit(Entity<CargoTelepadComponent> ent, ref ComponentInit args)
    {
        _linker.EnsureSinkPorts(ent.Owner, ent.Comp.ReceiverPort);
    }

    [SubscribeLocalEvent]
    private void OnTelepadPowerChange(Entity<CargoTelepadComponent> ent, ref PowerChangedEvent args)
    {
        SetEnabled(ent);
    }

    [SubscribeLocalEvent]
    private void OnTelepadAnchorChange(Entity<CargoTelepadComponent> ent, ref AnchorStateChangedEvent args)
    {
        SetEnabled(ent);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<CargoTelepadComponent> ent, ref ComponentShutdown args)
    {
        foreach (var order in ent.Comp.CurrentOrders)
        {
            order.AssignedEntity = null;
        }
        ent.Comp.CurrentOrders.Clear();
    }

    [SubscribeLocalEvent]
    private void OnTelepadFulfillCargoOrder(ref FulfillCargoOrderEvent args)
    {
        if (args.Order.ApprovingConsole is not { } approvingConsole)
            return;

        var query = EntityQueryEnumerator<CargoTelepadComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var telepad, out var xform))
        {
            if (telepad.CurrentState != CargoTelepadState.Idle
                || !this.IsPowered(uid, EntityManager)
                || _station.GetOwningStation(uid, xform) != args.Station
                || !IsLinkedToConsole(uid, GetEntity(approvingConsole)))
                continue;

            telepad.NextTeleport = Timing.CurTime + telepad.Delay;
            telepad.CurrentOrders.Add(args.Order);
            args.Handled = true;
            args.Order.AssignedEntity = GetNetEntity(uid);
            return;
        }
    }

    [SubscribeLocalEvent]
    private void OnOrderRemoved(Entity<CargoTelepadComponent> ent, ref CargoOrderRemovedEvent args)
    {
        CargoOrderData? order = null;
        for (var i = 0; i < ent.Comp.CurrentOrders.Count; i++)
        {
            order = ent.Comp.CurrentOrders[i];
            if (args.OrderId == order.OrderId)
                break;
        }
        if (order != null)
            ent.Comp.CurrentOrders.Remove(order);
    }

    private void UpdateTelepad()
    {
        var query = EntityQueryEnumerator<CargoTelepadComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var telepad, out var xform))
        {
            if (telepad.CurrentState == CargoTelepadState.Unpowered)
                continue;

            if (Timing.CurTime < telepad.NextTeleport)
            {
                telepad.CurrentState = CargoTelepadState.Idle;
                _appearance.SetData(uid, CargoTelepadVisuals.State, CargoTelepadState.Idle);
                continue;
            }

            telepad.NextTeleport = Timing.CurTime + telepad.Delay;

            if (telepad.CurrentOrders.Count == 0)
                continue;

            var currentOrder = telepad.CurrentOrders.First();
            if (currentOrder.NumDispatched >= currentOrder.OrderQuantity)
            {
                telepad.CurrentOrders.Remove(currentOrder);
            }
            else if (FulfillOrder(currentOrder, xform.Coordinates, telepad.PrinterOutput))
            {
                currentOrder.NumDispatched++;
                if (currentOrder.NumDispatched >= currentOrder.OrderQuantity)
                    telepad.CurrentOrders.Remove(currentOrder);

                var teleportSound = telepad.TeleportSound;
                var audioParams = teleportSound.Params;
                audioParams = audioParams.AddVolume(-8f);
                _audio.PlayPvs(_audio.ResolveSound(telepad.TeleportSound), uid, audioParams);

                if (_station.GetOwningStation(uid) is { } station)
                    UpdateOrders(station);

                telepad.CurrentState = CargoTelepadState.Teleporting;
                _appearance.SetData(uid, CargoTelepadVisuals.State, CargoTelepadState.Teleporting);
            }
        }
    }

    private bool IsLinkedToConsole(EntityUid uid, EntityUid? approvingConsole)
    {
        if (approvingConsole is null
            || !TryComp<DeviceLinkSinkComponent>(uid, out var sinkComponent))
            return false;

        return sinkComponent.LinkedSources.Any(ent => ent == approvingConsole.Value);
    }

    private void SetEnabled(Entity<CargoTelepadComponent> ent, ApcPowerReceiverComponent? receiver = null, TransformComponent? xform = null)
    {
        // False due to AllCompsOneEntity test where they may not have the powerreceiver.
        if (!Resolve(ent.Owner, ref receiver, ref xform, false))
            return;

        var disabled = !receiver.Powered || !xform.Anchored;

        // Turn off if disabled
        // Only change to Idle if off
        // don't overwrite teleporting state
        if (disabled)
        {
            ent.Comp.CurrentState = CargoTelepadState.Unpowered;
        }
        else if (ent.Comp.CurrentState == CargoTelepadState.Unpowered)
        {
            ent.Comp.NextTeleport = Timing.CurTime + ent.Comp.Delay;
            ent.Comp.CurrentState = CargoTelepadState.Idle;
        }

        _appearance.SetData(ent.Owner, CargoTelepadVisuals.State, ent.Comp.CurrentState);
    }
}
