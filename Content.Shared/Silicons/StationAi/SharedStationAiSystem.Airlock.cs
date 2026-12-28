using Content.Shared.Actions;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.Doors.Components;
using Robust.Shared.Serialization;
using Content.Shared.Electrocution;
using Content.Shared.Remotes.EntitySystems;

namespace Content.Shared.Silicons.StationAi;

// Handles airlock radial
public abstract partial class SharedStationAiSystem
{
    [Dependency] private ISharedAdminLogManager _adminLogger = default!;

    private void InitializeAirlock()
    {
        SubscribeLocalEvent<DoorBoltComponent, StationAiBoltEvent>(OnAirlockBolt);
        SubscribeLocalEvent<AirlockComponent, StationAiEmergencyAccessEvent>(OnAirlockEmergencyAccess);
        SubscribeLocalEvent<ElectrifiedComponent, StationAiElectrifiedEvent>(OnElectrified);
        SubscribeLocalEvent<StationAiHeldComponent, OpenDoorRadialMenuEvent>(OnOpenDoorRadialMenu);
    }

    private void OnOpenDoorRadialMenu(Entity<StationAiHeldComponent> ent, ref OpenDoorRadialMenuEvent args)
    {
        _uiSystem.OpenUi(ent.Owner, DoorRemoteUiKey.Key, args.Performer);
        args.Handled = true;
    }

    /// <summary>
    /// Attempts to bolt door. If wire was cut (AI or for bolts) or its not powered - notifies AI and does nothing.
    /// </summary>
    private void OnAirlockBolt(EntityUid ent, DoorBoltComponent component, StationAiBoltEvent args)
    {
        if (!HasComp<StationAiHeldComponent>(args.User))
        {
            _adminLogger.Add(LogType.Action,
                $"{args.User} attempted to change bolt status on {ent} to [{args.Bolted}] using the Station AI radial without having StationAiHeldComponent.");
            return;
        }

        if (component.BoltWireCut || !PowerReceiver.IsPowered(ent))
        {
            ShowDeviceNotRespondingPopup(args.User);
            _adminLogger.Add(LogType.Action,
                $"{args.User} was unable to change bolt status on {ent} to [{args.Bolted}] using the Station AI radial because it was unpowered.");
            return;
        }

        if (!_access.IsAllowed(args.User, ent))
        {
            ShowDeviceNoAccessPopup(args.User);
            _adminLogger.Add(LogType.Action,
                $"{args.User} was unable to change bolt status on {ent} to [{args.Bolted}] using the Station AI radial because they had no access.");
            return;
        }

        var setResult = _doors.TrySetBoltDown((ent, component), args.Bolted, args.User, predicted: true);
        if (!setResult)
        {
            _adminLogger.Add(LogType.Action,
                $"{args.User} was unable to change bolt status on {ent} to [{args.Bolted}] using the Station AI radial.");
            ShowDeviceNotRespondingPopup(args.User);
        }
        else
        {
            _adminLogger.Add(LogType.Action, $"{args.User} set bolt status on {ent} to [{args.Bolted}] using the Station AI radial.");
        }
    }

    /// <summary>
    /// Attempts to toggle the door's emergency access. If wire was cut (AI) or its not powered - notifies AI and does nothing.
    /// </summary>
    private void OnAirlockEmergencyAccess(EntityUid ent, AirlockComponent component, StationAiEmergencyAccessEvent args)
    {
        if (!HasComp<StationAiHeldComponent>(args.User))
        {
            _adminLogger.Add(LogType.Action,
                $"{args.User} attempted to change emergency access status on {ent} to [{args.EmergencyAccess}] using the Station AI radial without having StationAiHeldComponent.");
            return;
        }

        if (!PowerReceiver.IsPowered(ent))
        {
            ShowDeviceNotRespondingPopup(args.User);
            _adminLogger.Add(LogType.Action,
                $"{args.User} was unable to change emergency access status on {ent} to [{args.EmergencyAccess}] using the Station AI radial because it was unpowered.");
            return;
        }

        if (!_access.IsAllowed(args.User, ent))
        {
            ShowDeviceNoAccessPopup(args.User);
            _adminLogger.Add(LogType.Action,
                $"{args.User} was unable to change emergency access status on {ent} to [{args.EmergencyAccess}] using the Station AI radial because they had no access.");
            return;
        }

        _airlocks.SetEmergencyAccess((ent, component), args.EmergencyAccess, args.User, predicted: true);
        _adminLogger.Add(LogType.Action, $"{args.User} set emergency access status on {ent} to [{args.EmergencyAccess}] using the Station AI radial.");
    }

    /// <summary>
    /// Attempts to electrify the door. If wire was cut (AI or for one of power-wires) or its not powered - notifies AI and does nothing.
    /// </summary>
    private void OnElectrified(EntityUid ent, ElectrifiedComponent component, StationAiElectrifiedEvent args)
    {
        if (!HasComp<StationAiHeldComponent>(args.User))
        {
            _adminLogger.Add(LogType.Action,
                $"{args.User} attempted to change electrified status on {ent} to [{args.Electrified}] using the Station AI radial without having StationAiHeldComponent.");
            return;
        }

        if (component.IsWireCut || !PowerReceiver.IsPowered(ent))
        {
            ShowDeviceNotRespondingPopup(args.User);
            _adminLogger.Add(LogType.Action,
                $"{args.User} was unable to change electrified status on {ent} to [{args.Electrified}] using the Station AI radial because it was unpowered.");
            return;
        }

        if (!_access.IsAllowed(args.User, ent))
        {
            ShowDeviceNoAccessPopup(args.User);
            _adminLogger.Add(LogType.Action,
                $"{args.User} was unable to change electrified status on {ent} to [{args.Electrified}] using the Station AI radial because they had no access.");
            return;
        }

        _adminLogger.Add(LogType.Action, $"{args.User} set electrified status on {ent} to [{args.Electrified}] using the Station AI radial.");
        _electrify.SetElectrified((ent, component), args.Electrified);
        var soundToPlay = component.Enabled
            ? component.AirlockElectrifyEnabled
            : component.AirlockElectrifyDisabled;
        _audio.PlayLocal(soundToPlay, ent, args.User);
    }
}

/// <summary> Event for StationAI attempt at bolting/unbolting door. </summary>
[Serializable, NetSerializable]
public sealed class StationAiBoltEvent : BaseStationAiAction
{
    /// <summary> Marker, should be door bolted or unbolted. </summary>
    public bool Bolted;
}

/// <summary> Event for StationAI attempt at setting emergency access for door on/off. </summary>
[Serializable, NetSerializable]
public sealed class StationAiEmergencyAccessEvent : BaseStationAiAction
{
    /// <summary> Marker, should door have emergency access on or off. </summary>
    public bool EmergencyAccess;
}

/// <summary> Event for StationAI attempt at electrifying/de-electrifying door. </summary>
[Serializable, NetSerializable]
public sealed class StationAiElectrifiedEvent : BaseStationAiAction
{
    /// <summary> Marker, should door be electrified or no. </summary>
    public bool Electrified;
}

public sealed partial class OpenDoorRadialMenuEvent : InstantActionEvent;
