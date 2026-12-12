using Content.Client.Popups;
using Content.Client.UserInterface.Controls;
using Content.Shared.Mech;
using Content.Shared.Mech.Components;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controllers;

namespace Content.Client.Mech.Ui;

[UsedImplicitly]
public sealed partial class MechEquipmentRadialUIController : UIController
{
    [Dependency] private IEntityManager _entManager = default!;
    [UISystemDependency] private PopupSystem _popup = default!;

    private SimpleRadialMenu? _menu;

    /// <summary>
    /// Opens the mech equipment selection menu.
    /// </summary>
    public void OpenRadialMenu(Entity<MechComponent> mech)
    {
        _menu?.Close();
        _menu = null;

        if (mech.Comp.EquipmentContainer.ContainedEntities.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("mech-radial-no-equipment"), mech.Owner);
            return;
        }

        _menu = UIManager.CreateWindow<SimpleRadialMenu>();
        var options = ConvertToButtons(mech.Comp);
        _menu.SetButtons(options);
        _menu.OpenCentered();
    }

    private List<RadialMenuOptionBase> ConvertToButtons(MechComponent mechComp)
    {
        var options = new List<RadialMenuOptionBase>
        {
            new RadialMenuActionOption<NetEntity?>(SelectEquipment, null)
            {
                ToolTip = Loc.GetString("mech-radial-no-equipment"),
                IconSpecifier = null
            }
        };

        foreach (var equipment in mechComp.EquipmentContainer.ContainedEntities)
        {
            if (!_entManager.TryGetComponent<MetaDataComponent>(equipment, out var metaData))
                continue;

            var tooltip = metaData.EntityName;
            var netEntity = _entManager.GetNetEntity(equipment);
            var option = new RadialMenuActionOption<NetEntity?>(SelectEquipment, netEntity)
            {
                ToolTip = tooltip,
                IconSpecifier = RadialMenuIconSpecifier.With(equipment),
            };

            options.Add(option);
        }

        return options;
    }

    private void SelectEquipment(NetEntity? equipment)
    {
        var message = new RequestMechEquipmentSelectEvent
        {
            Equipment = equipment,
        };

        _entManager.RaisePredictiveEvent(message);
    }
}
