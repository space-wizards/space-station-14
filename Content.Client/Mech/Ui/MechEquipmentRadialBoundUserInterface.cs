using Content.Client.UserInterface.Controls;
using Content.Shared.Mech;
using Content.Shared.Mech.Components;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Shared.Utility;

namespace Content.Client.Mech.Ui;

/// <summary> BUI for handling mech equipment selection via a radial menu. </summary>
[UsedImplicitly]
public sealed partial class MechEquipmentRadialBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private SimpleRadialMenu? _menu;

    /// <inheritdoc/>
    protected override void Open()
    {
        if (!EntMan.TryGetComponent<MechComponent>(Owner, out var mech))
            return;

        base.Open();

        _menu = this.CreateWindow<SimpleRadialMenu>();
        _menu.SetButtons(ConvertToButtons(mech));
        _menu.OpenAtPreferredPosition(Owner, personal: true);
    }

    private IEnumerable<RadialMenuOptionBase> ConvertToButtons(MechComponent mech)
    {
        var isNoEquipmentCurrentlySelected = mech.CurrentSelectedEquipment == null;
        yield return new RadialMenuActionOption<NetEntity?>(SelectEquipment, null)
        {
            ToolTip = Loc.GetString("mech-radial-no-equipment"),
            IconSpecifier = RadialMenuIconSpecifier.With(
                new SpriteSpecifier.Rsi(new ResPath("/Textures/Interface/Actions/actions_mecha_equipment.rsi"),
                    "nothing")),
            IsSelected = isNoEquipmentCurrentlySelected,
            IsDisabled = isNoEquipmentCurrentlySelected
        };

        foreach (var equipment in mech.EquipmentContainer.ContainedEntities)
        {
            if (!EntMan.TryGetComponent<MetaDataComponent>(equipment, out var metaData))
                continue;

            var isSelected = mech.CurrentSelectedEquipment == equipment;
            yield return new RadialMenuActionOption<NetEntity?>(SelectEquipment, EntMan.GetNetEntity(equipment))
            {
                ToolTip = metaData.EntityName,
                IconSpecifier = RadialMenuIconSpecifier.With(equipment),
                IsSelected = isSelected,
                IsDisabled = isSelected
            };
        }
    }

    private void SelectEquipment(NetEntity? equipment)
    {
        var message = new RequestMechEquipmentSelectMessage(equipment);
        SendPredictedMessage(message);
    }
}
