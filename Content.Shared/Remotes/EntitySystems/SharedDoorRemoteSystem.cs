using Content.Shared.Access.Components;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;
using Content.Shared.Electrocution;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Remotes.Components;
using Content.Shared.Tag;
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Serialization;
using Robust.Shared.Timing;

namespace Content.Shared.Remotes.EntitySystems;

public abstract partial class SharedDoorRemoteSystem : EntitySystem
{
    [Dependency] private SharedAirlockSystem _airlock = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoorSystem _doorSystem = default!;
    [Dependency] private SharedElectrocutionSystem _electrify = default!;
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private SharedPowerReceiverSystem _powerReceiver = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private ISharedAdminLogManager _adminLogger = default!;
    [Dependency] private TagSystem _tagSystem = default!;
    [Dependency] protected IGameTiming Timing = default!;


    public override void Initialize()
    {
        SubscribeLocalEvent<DoorRemoteComponent, DoorRemoteModeChangeMessage>(OnDoorRemoteModeChange);
        SubscribeLocalEvent<DoorRemoteComponent, BeforeRangedInteractEvent>(OnBeforeInteract);
    }

    private void OnDoorRemoteModeChange(Entity<DoorRemoteComponent> ent, ref DoorRemoteModeChangeMessage args)
    {
        ent.Comp.Mode = args.Mode;
        Dirty(ent);
    }

    private void OnBeforeInteract(Entity<DoorRemoteComponent> entity, ref BeforeRangedInteractEvent args)
    {
        if (args.Handled)
            return;

        if (args.Target is not { } target)
            return;

        args.Handled = TryUseRemote(entity.AsNullable(), args.User, target);
    }

    /// <summary>
    /// Try to use the remote on a target door, applying the remote's currently selected operating mode.
    /// </summary>
    /// <param name="remote">The remote being used.</param>
    /// <param name="user">The user of the remote.</param>
    /// <param name="target">The target door.</param>
    /// <returns>Whether the interaction was handled by the remote.</returns>
    public bool TryUseRemote(Entity<DoorRemoteComponent?> remote, EntityUid user, EntityUid target)
    {
        if (!Resolve(remote, ref remote.Comp, false))
            return false;

        var isAirlock = TryComp<AirlockComponent>(target, out var airlockComp);

        if (!TryComp<DoorComponent>(target, out var doorComp)
            || (
                remote.Comp.RequireInRangeUnoccluded
                && !_examine.InRangeUnOccluded(user, target, SharedInteractionSystem.MaxRaycastRange)
            ))
        {
            return false;
        }

        if (!_powerReceiver.IsPowered(target))
        {
            _popup.PopupEntity(Loc.GetString("door-remote-no-power"), user, user);
            return true;
        }

        var accessTarget = remote.Owner;
        // This covers the accesses the REMOTE has, and is not effected by the user's ID card.
        if (remote.Comp.IncludeUserAccess) // Allows some door remotes to inherit the user's access.
        {
            // This covers the accesses the USER has, which always includes the remote's access since holding a remote acts like holding an ID card.
            accessTarget = user;
        }

        if (!_whitelist.CheckBoth(target, remote.Comp.DoorBlacklist, remote.Comp.DoorWhitelist))
            return true;

        // Only let remote work on doors that have AccessReader; otherwise, it works on anything with a Door component (curtains, fence gates, etc)
        if (TryComp<AccessReaderComponent>(target, out var accessComponent))
        {
            // Has an access reader component. Check access.
            if (!_doorSystem.HasAccess(target, accessTarget, doorComp, accessComponent))
            {
                if (isAirlock)
                    _doorSystem.Deny(target, doorComp, user: user, predicted: true);

                _popup.PopupEntity(Loc.GetString("door-remote-denied"), user, user);
                return true;
            }
        }

        switch (remote.Comp.Mode)
        {
            case OperatingMode.OpenClose:
                if (_doorSystem.TryToggleDoor(target, doorComp, user: user, predicted: true))
                {
                    _adminLogger.Add(LogType.Action,
                        LogImpact.Medium,
                        $"{ToPrettyString(user):player} used {ToPrettyString(remote.Owner)} on {ToPrettyString(target)}: {doorComp.State}");
                }

                break;
            case OperatingMode.ToggleBolts:
                if (TryComp<DoorBoltComponent>(target, out var boltsComp))
                {
                    if (!boltsComp.BoltWireCut)
                    {
                        _doorSystem.TrySetBoltDown((target, boltsComp),
                            !boltsComp.BoltsDown,
                            user: user,
                            predicted: true);
                        _adminLogger.Add(LogType.Action,
                            LogImpact.Medium,
                            $"{ToPrettyString(user):player} used {ToPrettyString(remote.Owner)} on {ToPrettyString(target)} to {(boltsComp.BoltsDown ? "" : "un")}bolt it");
                    }
                }

                break;
            case OperatingMode.ToggleEmergencyAccess:
                if (airlockComp != null)
                {
                    _airlock.SetEmergencyAccess((target, airlockComp),
                        !airlockComp.EmergencyAccess,
                        user: user,
                        predicted: true);
                    _adminLogger.Add(LogType.Action,
                        LogImpact.Medium,
                        $"{ToPrettyString(user):player} used {ToPrettyString(remote.Owner)} on {ToPrettyString(target)} to set emergency access {(airlockComp.EmergencyAccess ? "on" : "off")}");
                }

                break;
            case OperatingMode.ToggleOvercharge:
                if (TryComp<ElectrifiedComponent>(target, out var eletrifiedComp) && !eletrifiedComp.IsWireCut)
                {
                    _electrify.SetElectrified((target, eletrifiedComp), !eletrifiedComp.Enabled);
                    var soundToPlay = eletrifiedComp.Enabled
                        ? eletrifiedComp.AirlockElectrifyEnabled
                        : eletrifiedComp.AirlockElectrifyDisabled;
                    _audio.PlayLocal(soundToPlay, target, user);
                    _adminLogger.Add(LogType.Action,
                        LogImpact.Medium,
                        $"{ToPrettyString(user):player} used {ToPrettyString(remote.Owner)} on {ToPrettyString(target)} to {(eletrifiedComp.Enabled ? "" : "un")}electrify it");
                }

                break;
            default:
                throw new InvalidOperationException(
                    $"{nameof(DoorRemoteComponent)} had invalid mode {remote.Comp.Mode}");
        }

        return true;
    }
}

[Serializable, NetSerializable]
public sealed class DoorRemoteModeChangeMessage : BoundUserInterfaceMessage
{
    public OperatingMode Mode;
}

[Serializable, NetSerializable]
public enum DoorRemoteUiKey : byte
{
    Key
}
