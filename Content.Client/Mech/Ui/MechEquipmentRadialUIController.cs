using Content.Client.UserInterface.Controls;
using Content.Shared.Mech;
using Content.Shared.Mech.Components;
using JetBrains.Annotations;
using Robust.Client.UserInterface.Controllers;

namespace Content.Client.Mech.Ui;

[UsedImplicitly]
public sealed partial class MechEquipmentRadialUIController : UIController
{
    [Dependency] private IEntityManager _entManager = default!;

    private SimpleRadialMenu? _menu;

    public void OpenRadialMenu(EntityUid mechEntity)
    {
        if (_menu != null)
            CloseMenu();

        if (!_entManager.TryGetComponent<MechComponent>(mechEntity, out var mechComp))
            return;

        _menu = UIManager.CreateWindow<SimpleRadialMenu>();
        var options = ConvertToButtons(mechComp);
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
            options.Add(new RadialMenuActionOption<NetEntity?>(SelectEquipment, _entManager.GetNetEntity(equipment))
            {
                ToolTip = tooltip,
                IconSpecifier = RadialMenuIconSpecifier.With(equipment)
            });
        }

        return options;
    }

    private void SelectEquipment(NetEntity? equipment)
    {
        _entManager.RaisePredictiveEvent(new RequestMechEquipmentSelectEvent { Equipment = equipment });
    }

    private void CloseMenu()
    {
        if (_menu == null)
            return;

        _menu.Close();
        _menu = null;
    }
}
