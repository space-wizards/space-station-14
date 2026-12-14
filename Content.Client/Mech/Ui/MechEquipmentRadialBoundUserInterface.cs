using Content.Client.UserInterface.Controls;
using Content.Shared.Mech;
using Content.Shared.Mech.Components;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Shared.Utility;

namespace Content.Client.Mech.Ui;

[UsedImplicitly]
public sealed partial class MechEquipmentRadialBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private SimpleRadialMenu? _menu;

    protected override void Open()
    {
        if (!EntMan.TryGetComponent<MechComponent>(Owner, out var mech))
            return;

        base.Open();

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
                IconSpecifier = RadialMenuIconSpecifier.With(new SpriteSpecifier.Rsi(new ResPath("/Textures/Interface/Actions/actions_mecha_equipment.rsi"), "nothing")),
                IsSelected = mech.CurrentSelectedEquipment == null,
                IsDisabled = mech.CurrentSelectedEquipment == null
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
                IsSelected = mech.CurrentSelectedEquipment == equipment,
                IsDisabled = mech.CurrentSelectedEquipment == equipment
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
