using Content.Server.Administration.Logs;
using Content.Server.Administration.Managers;
using Content.Server.EUI;
using Content.Shared.Administration;
using Content.Shared.Database;
using Content.Shared.DeviceNetwork;
using Content.Shared.DeviceNetwork.Components;
using Content.Shared.Eui;
using Content.Shared.Fax;
using Content.Shared.Fax.Components;
using Content.Shared.Follower;
using Content.Shared.Ghost.Components;
using Content.Shared.Paper;
using Robust.Shared.Prototypes;

namespace Content.Server.Fax.AdminUI;

public sealed partial class AdminFaxEui : BaseEui
{
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private IAdminManager _adminManager = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    private readonly ServerFaxSystem _faxSystem;
    private readonly FollowerSystem _followerSystem;

    public AdminFaxEui()
    {
        IoCManager.InjectDependencies(this);
        _faxSystem = IoCManager.Resolve<IEntitySystemManager>().GetEntitySystem<ServerFaxSystem>();
        _followerSystem = IoCManager.Resolve<IEntitySystemManager>().GetEntitySystem<FollowerSystem>();
    }

    public override void Opened()
    {
        StateDirty();
    }

    public override AdminFaxEuiState GetNewState()
    {
        var faxes = _entityManager.EntityQueryEnumerator<FaxMachineComponent, DeviceNetworkComponent>();
        var entries = new List<AdminFaxEntry>();
        while (faxes.MoveNext(out var uid, out var fax, out var device))
        {
            entries.Add(new AdminFaxEntry(_entityManager.GetNetEntity(uid), fax.Name, DeviceLocalizationHelpers.GetAddressFromId(device)));
        }
        return new AdminFaxEuiState(entries);
    }

    public override void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);

        switch (msg)
        {
            case AdminFaxEuiMsg.Follow followData:
            {
                if (Player.AttachedEntity == null ||
                    !_entityManager.HasComponent<GhostComponent>(Player.AttachedEntity.Value))
                    return;

                _followerSystem.StartFollowingEntity(Player.AttachedEntity.Value, _entityManager.GetEntity(followData.TargetFax));
                break;
            }
            case AdminFaxEuiMsg.Send sendData:
            {
                var target = _entityManager.GetEntity(sendData.Target);
                string? prototypeId = null;
                var title = sendData.Title;
                var content = sendData.Content;
                if (!string.IsNullOrWhiteSpace(sendData.PrototypeId))
                {
                    prototypeId = sendData.PrototypeId.Trim();

                    if (!_adminManager.HasAdminFlag(Player, AdminFlags.Spawn))
                        return;

                    if (!_prototypeManager.HasIndex<EntityPrototype>(prototypeId))
                        return;

                    // Omitted overrides keep the spawned prototype's name and text.
                    if (string.IsNullOrWhiteSpace(title))
                        title = null;

                    if (string.IsNullOrEmpty(content))
                        content = null;
                }
                else if (string.IsNullOrWhiteSpace(sendData.Title) || string.IsNullOrWhiteSpace(sendData.Content))
                {
                    return;
                }

                var printout = new FaxPrintout(content, title, null, prototypeId, sendData.StampState,
                        new() { new StampDisplayInfo { StampedName = sendData.From, StampedColor = sendData.StampColor } },
                        locked: sendData.Locked);
                var payload = _faxSystem.GetPayload(printout, prototypeId ?? FaxSystem.PaperId);
                _faxSystem.Receive(target, payload);

                if (prototypeId != null && _entityManager.TryGetComponent<FaxMachineComponent>(target, out var fax))
                {
                    _adminLogger.Add(LogType.EntitySpawn,
                        LogImpact.Medium,
                        $"{Player:actor} sent admin fax with entity prototype {prototypeId} to \"{fax.Name}\" {_entityManager.ToPrettyString(target):tool}");
                }

                break;
            }
        }
    }
}
