using Content.Shared.DeviceConfigurator;
using Content.Shared.DeviceConfigurator.Components;
using Content.Shared.DeviceNetwork;
using Content.Shared.DeviceNetwork.Systems;
using Robust.Client.UserInterface;

namespace Content.Client.NetworkConfigurator;

public sealed partial class NetworkConfiguratorListBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [Dependency] private DeviceNetworkSystem _device = default!;

    [ViewVariables]
    private NetworkConfiguratorListMenu? _listMenu;

    private readonly List<DeviceConfiguratorEntry> _cache = new();

    protected override void Open()
    {
        base.Open();

        _listMenu = this.CreateWindow<NetworkConfiguratorListMenu>();
        _listMenu.ClearButton.OnPressed += _ => OnClearButtonPressed();
        _listMenu.OnRemoveAddress += OnRemoveButtonPressed;
        Update();
    }

    public override void Update()
    {
        base.Update();

        if (!EntMan.TryGetComponent(Owner, out NetworkConfiguratorComponent? config))
            return;

        _cache.Clear();
        foreach (var (addressId, (prefix, name)) in config.NamedDevices)
        {
            var addressStr = _device.GetAddress(new LocDeviceAddress(addressId, prefix));
            _cache.Add(new DeviceConfiguratorEntry(name, addressStr, addressId));
        }

        _listMenu?.UpdateState(_cache);
    }

    private void OnClearButtonPressed()
    {
        SendPredictedMessage(new NetworkConfiguratorListClearDevicesMessage());
    }

    private void OnRemoveButtonPressed(DeviceAddress address)
    {
        SendPredictedMessage(new NetworkConfiguratorRemoveDeviceMessage(address));
    }
}
