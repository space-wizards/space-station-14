using Content.Shared.DeviceNetwork.Components;
using Content.Shared.DeviceNetwork.Components.Networks;
using Content.Shared.DeviceNetwork.Events;
using Content.Shared.Examine;
using Content.Shared.GameTicking.Events;
using Robust.Shared.GameStates;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Shared.DeviceNetwork.Systems;

/// <summary>
/// Entity system that handles everything device network related.
/// Device networking allows machines and devices to communicate with each other
/// while adhering to restrictions like range or being connected to the same power network.
/// </summary>
public sealed partial class DeviceNetworkSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _protoMan = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MetaDataSystem _metaSystem = default!;
    [Dependency] private SharedTransformSystem _transformSystem = default!;
    [Dependency] private SharedPvsOverrideSystem _pvsOverride = default!;

    [Dependency] private EntityQuery<DeviceNetworkComponent> _deviceQuery;
    [Dependency] private EntityQuery<DeviceNetworkManagerComponent> _deviceManagerQuery;
    [Dependency] private EntityQuery<JammedDeviceComponent> _jammedDeviceQuery;

    private Device[] _deviceCache = [];
    private EntityUid[] _entityCache = [];
    private readonly List<Entity<DeviceNetworkManagerComponent>> _managerCache = new();

    [SubscribeLocalEvent]
    private void OnRoundStart(RoundStartingEvent ev)
    {
        EnsureAddressManager();
    }

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<DeviceAddressManagerComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.Key = _random.Next();
        _pvsOverride.AddGlobalOverride(ent);
        Dirty(ent);
    }

    /// <summary>
    /// Checks whether the device is jammed to cancel the packet.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnBeforePacketReceived(Entity<JammedDeviceComponent> ent, ref BeforePacketSentEvent args)
    {
        if (CheckJammedDevice(ent.Owner, args.NetId))
            args.Cancelled = true;
    }

    /// <summary>
    /// Shows a device address on examine.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnExamine(Entity<DeviceNetworkComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.ExaminableAddress)
            args.PushText(Loc.GetString(ent.Comp.ExamineMessage, ("address", GetAddress(ent.AsNullable()))));
    }

    /// <summary>
    /// Resolves the frequencies and attempts to connect some devices when a map starts.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnMapInit(Entity<DeviceNetworkComponent> ent, ref MapInitEvent args)
    {
        // Devices can be initialized before the round starts.
        EnsureAddressManager();

        var device = ent.Comp;
        if (device.ReceiveFrequency == null
            && device.ReceiveFrequencyId != null
            && _protoMan.TryIndex(device.ReceiveFrequencyId, out var receive))
        {
            device.ReceiveFrequency = new DeviceFrequency(receive.Frequency);
        }

        if (device.TransmitFrequency == null
            && device.TransmitFrequencyId != null
            && _protoMan.TryIndex(device.TransmitFrequencyId, out var xmit))
        {
            device.TransmitFrequency = new DeviceFrequency(xmit.Frequency);
        }

        DirtyFields(ent.AsNullable(),
            null,
            nameof(DeviceNetworkComponent.ReceiveFrequency),
            nameof(DeviceNetworkComponent.TransmitFrequency));

        // Clients should never connect spawn menu entities because it can't assign device IDs.
        if (_net.IsClient || !ent.Comp.AutoConnect)
            return;

        ConnectDevice(ent.AsNullable());
    }

    /// <summary>
    /// Connects devices after they enter PVS on the client.
    /// This is needed to synchronize the state of server and client versions of
    /// <see cref="DeviceNetworkManagerComponent"/> without fully networking it.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnStartup(Entity<DeviceNetworkComponent> ent, ref ComponentStartup args)
    {
        if (_net.IsClient && ent.Comp.ConnectedNets.Count > 0)
            ConnectDevice(ent.AsNullable());
    }

    /// <summary>
    /// Disconnects the device from all networks on its component shutdown.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnNetworkShutdown(Entity<DeviceNetworkComponent> ent, ref ComponentShutdown args)
    {
        DisconnectDevice(ent.AsNullable());
    }

    /// <summary>
    /// Adds an initialized device network manager to global PVS override.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnManagerMapInit(Entity<DeviceNetworkManagerComponent> ent, ref MapInitEvent args)
    {
        _pvsOverride.AddGlobalOverride(ent.Owner);
    }

    /// <summary>
    /// Reconnect all devices that are connected to a network manager that's shutting down.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnManagerShutdown(Entity<DeviceNetworkManagerComponent> ent, ref ComponentShutdown args)
    {
        Extensions.EnsureLength(ref _entityCache, ent.Comp.Devices.Count);

        var i = 0;
        foreach (var device in ent.Comp.Devices.Values)
        {
            if (TerminatingOrDeleted(device.Owner))
                continue;

            _entityCache[i] = device.Owner;
            i++;
        }

        foreach (var uid in _entityCache.AsSpan(0, i))
        {
            ReconnectDevice(uid);
        }
    }

    /// <summary>
    /// Delete all <see cref="DeviceNetworkManagerComponent"/>s
    /// that control an entity that's now being terminated.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnRelatedTermination(Entity<DeviceManagerRelatedComponent> ent, ref EntityTerminatingEvent args)
    {
        foreach (var manager in ent.Comp.Managers)
        {
            if (TerminatingOrDeleted(manager))
                continue;

            var ev = new DeviceManagerRelatedShutdownEvent(ent.Owner);
            RaiseLocalEvent(manager, ref ev);
        }
    }

    /// <summary>
    /// Ensures that a device address manager is available.
    /// </summary>
    private void EnsureAddressManager()
    {
        if (_net.IsServer && !TrySingle<DeviceAddressManagerComponent>(out _))
            AddComp<DeviceAddressManagerComponent>(Spawn());
    }

    /// <summary>
    /// Sends a <see cref="DeviceNetworkPacketEvent{T}"/> event to all currently available and targeted devices.
    /// </summary>
    /// <param name="network">The network selected for dispatch.</param>
    /// <param name="packet">The event to raise on all receiving devices.</param>
    /// <typeparam name="T">Type of the network payload sent with the packet.</typeparam>
    private void SendPacket<T>(Entity<DeviceNetworkManagerComponent> network, ref DeviceNetworkPacketEvent<T> packet) where T : INetworkPayload
    {
        if (packet.Address == null)
        {
            // Broadcast to all listening devices
            if (!network.Comp.ListeningDevices.TryGetValue(packet.Frequency, out var devices)
                || !CheckRecipientsList(packet, ref devices))
                return;

            Extensions.EnsureLength(ref _deviceCache, devices.Count);
            devices.CopyTo(_deviceCache);
            SendToConnections(_deviceCache.AsSpan(0, devices.Count), packet);
        }
        else
        {
            // Send to devices that receive everything, and also the target device address
            var totalDevices = 0;
            var hasTargetedDevice = false;
            if (network.Comp.ReceiveAllDevices.TryGetValue(packet.Frequency, out var devices))
            {
                totalDevices += devices.Count;
            }

            if (!TryGetDevice(network, packet.Address.Value, out var device))
                return;

            if (!device.Value.ReceiveAll &&
                device.Value.ReceiveFrequency == packet.Frequency)
            {
                totalDevices += 1;
                hasTargetedDevice = true;
            }

            Extensions.EnsureLength(ref _deviceCache, totalDevices);
            devices?.CopyTo(_deviceCache);
            if (hasTargetedDevice)
                _deviceCache[totalDevices - 1] = device.Value;

            SendToConnections(_deviceCache.AsSpan(0, totalDevices), packet);
        }
    }

    /// <summary>
    /// Sends the <see cref="BeforeBroadcastAttemptEvent"/> to the sending entity if the packets SendBeforeBroadcastAttemptEvent field is set to true.
    /// The recipients are set to the modified recipient list.
    /// </summary>
    /// <returns>False if the broadcast was canceled.</returns>
    private bool CheckRecipientsList<T>(DeviceNetworkPacketEvent<T> packet, ref HashSet<Device> recipients) where T : INetworkPayload
    {
        if (!packet.Sender.Comp.SendBroadcastAttemptEvent)
            return true;

        var beforeBroadcastAttemptEvent = new BeforeBroadcastAttemptEvent(recipients);
        RaiseLocalEvent(packet.Sender, ref beforeBroadcastAttemptEvent, true);

        if (beforeBroadcastAttemptEvent.Cancelled || beforeBroadcastAttemptEvent.ModifiedRecipients == null)
            return false;

        recipients = beforeBroadcastAttemptEvent.ModifiedRecipients;
        return true;
    }

    /// <summary>
    /// Raises a <see cref="DeviceNetworkPacketEvent{T}"/> on a span of <see cref="Device"/>s.
    /// </summary>
    /// <param name="connections">A span of devices to raise the event on.</param>
    /// <param name="packet">The event to raise on all entities.</param>
    /// <typeparam name="T">Type of the network payload sent with the packet.</typeparam>
    private void SendToConnections<T>(ReadOnlySpan<Device> connections, DeviceNetworkPacketEvent<T> packet) where T : INetworkPayload
    {
        var xform = Transform(packet.Sender);
        var senderPos = _transformSystem.GetWorldPosition(xform);

        foreach (var connection in connections)
        {
            if (connection.Owner == packet.Sender.Owner)
                continue;

            var beforeEv = new BeforePacketSentEvent(
                packet.NetId,
                packet.Address,
                packet.Frequency,
                packet.SenderAddress,
                packet.Sender,
                xform,
                senderPos);
            RaiseLocalEvent(connection.Owner, ref beforeEv);

            if (beforeEv.Cancelled)
                continue;

            RaiseLocalEvent(connection.Owner, ref packet);
        }
    }
}
