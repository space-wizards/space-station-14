using Content.Client.Popups;
using Content.Client.UserInterface.Controls;
using Content.Shared.Mech;
using Content.Shared.Mech.Components;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.Mech.Ui;

[UsedImplicitly]
public sealed partial class MechEquipmentRadialBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [Dependency] private PopupSystem _popup = default!;

    private SimpleRadialMenu? _menu;

    protected override void Open()
    {
        base.Open();

        if (!EntMan.TryGetComponent<MechComponent>(Owner, out var mech))
        {
            Close();
            return;
        }

        if (mech.EquipmentContainer.ContainedEntities.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("mech-radial-no-equipment"), Owner);
            Close();
            return;
        }

        _menu = this.CreateWindow<SimpleRadialMenu>();
        _menu.SetButtons(ConvertToButtons(mech));
    }

    private IEnumerable<RadialMenuOptionBase> ConvertToButtons(MechComponent mech)
    {
        var options = new List<RadialMenuOptionBase>
        {
            new RadialMenuActionOption<NetEntity?>(SelectEquipment, null)
            {
                ToolTip = Loc.GetString("mech-radial-no-equipment"),
                IconSpecifier = null
            }
        };

        foreach (var equipment in mech.EquipmentContainer.ContainedEntities)
        {
            if (!EntMan.TryGetComponent<MetaDataComponent>(equipment, out var metaData))
                continue;

            var option = new RadialMenuActionOption<NetEntity?>(SelectEquipment, EntMan.GetNetEntity(equipment))
            {
                ToolTip = metaData.EntityName,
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

        EntMan.RaisePredictiveEvent(message);
    }
}
