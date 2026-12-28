using Content.Client.UserInterface.Controls;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;
using Robust.Shared.Configuration;
using Content.Shared.CCVar;

namespace Content.Client.Weapons.Ranged.UI;

/// <summary>
/// BUI for simple radial that helps to change battery-weapons fire mode.
/// </summary>
[Virtual]
public partial class BatteryWeaponFireModesBoundUserInterface(EntityUid owner, Enum uiKey)
    : BoundUserInterface(owner, uiKey)
{
    [Dependency] private IPrototypeManager _prototypeManager = default!;

    [Dependency] private EntityQuery<BatteryWeaponFireModesComponent> _fireModesQuery;

    [Dependency] private IConfigurationManager _cfg = default!;

    private SimpleRadialMenu? _menu;

    /// <inheritdoc/>
    public override void Update()
    {
        base.Update();

        UpdateButtons();
    }

    /// <inheritdoc />
    protected override void Open()
    {

        if (!_fireModesQuery.TryComp(Owner, out var fireModes))
            return;

        var models = CreateButtons(fireModes);
        if (models.Count <= 1)
            return;

        base.Open();

        _menu = this.CreateWindow<SimpleRadialMenu>();
        _menu.SetButtons(models);

        if (!_cfg.GetCVar(CCVars.ControlRadialLocation))
            _menu.Track(Owner);

        _menu.OpenOverMouseScreenPosition();
    }

    /// <summary>
    /// Collect options for radial menu from component's <see cref="BatteryWeaponFireModesComponent.FireModes"/>.
    /// </summary>
    protected virtual List<RadialMenuOptionBase> CreateButtons(BatteryWeaponFireModesComponent fireModes)
    {
        var list = new List<RadialMenuOptionBase>();

        for (var index = 0; index < fireModes.FireModes.Count; index++)
        {
            var fireMode = fireModes.FireModes[index];
            var entProto = _prototypeManager.Index(fireMode.Prototype);
            var isSelected = index == fireModes.CurrentFireMode;
            var option = new RadialMenuActionOption<int>(HandleSetFireMode, index)
            {
                ToolTip = entProto.Name,
                IconSpecifier = RadialMenuIconSpecifier.With(fireMode.ModeIcon),
                IsSelected = isSelected,
                IsDisabled = isSelected
            };

            list.Add(option);
        }

        return list;
    }

    private void UpdateButtons()
    {
        if (_menu == null || !_fireModesQuery.TryComp(Owner, out var fireModes))
            return;

        var models = CreateButtons(fireModes);
        if (models.Count <= 1)
        {
            Close();
            return;
        }

        _menu.SetButtons(models);
    }

    private void HandleSetFireMode(int modeIndex)
    {
        var msg = new BatteryWeaponFireModeChangeMessage { ModeIndex = modeIndex };
        SendPredictedMessage(msg);
    }
}
