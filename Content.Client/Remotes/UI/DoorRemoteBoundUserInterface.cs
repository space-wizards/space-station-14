using Content.Client.Stylesheets;
using Content.Client.UserInterface.Controls;
using Content.Shared.Remotes.Components;
using Content.Shared.Remotes.EntitySystems;
using Robust.Client.UserInterface;
using Robust.Shared.Configuration;
using Content.Shared.CCVar;
using Content.Shared.Silicons.StationAi;

namespace Content.Client.Remotes.UI;

public sealed partial class DoorRemoteBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [Dependency] private IConfigurationManager _cfg = default!;

    private SimpleRadialMenu? _menu;

    protected override void Open()
    {
        base.Open();

        if (!EntMan.TryGetComponent<DoorRemoteComponent>(Owner, out var remote))
            return;

        _menu = this.CreateWindow<SimpleRadialMenu>();
        if (!_cfg.GetCVar(CCVars.ControlRadialLocation) && !EntMan.TryGetComponent<StationAiCustomizationComponent>(Owner, out var brain))
            _menu.Track(Owner);
        var models = CreateButtons(remote.Mode, remote.Options);
        _menu.SetButtons(models);

        _menu.OpenOverMouseScreenPosition();
    }

    private IEnumerable<RadialMenuOptionBase> CreateButtons(OperatingMode selectedMode, List<DoorRemoteModeInfo> modeOptions)
    {
        var options = new List<RadialMenuOptionBase>();
        for (var i = 0; i < modeOptions.Count; i++)
        {
            var modeOption = modeOptions[i];

            var isSelected = modeOption.Mode == selectedMode;
            var option = new RadialMenuActionOption<OperatingMode>(HandleRadialMenuClick, modeOption.Mode)
            {
                IconSpecifier = RadialMenuIconSpecifier.With(modeOption.Icon),
                ToolTip = Loc.GetString(modeOption.Tooltip),
                IsSelected = isSelected,
                IsDisabled = isSelected,
                Order = i
            };
            options.Add(option);
        }

        return options;
    }

    private void HandleRadialMenuClick(OperatingMode mode)
    {
        var msg = new DoorRemoteModeChangeMessage { Mode = mode };
        SendPredictedMessage(msg);
    }
}
