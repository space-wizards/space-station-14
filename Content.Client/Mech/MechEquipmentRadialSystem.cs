using Content.Client.Mech.Ui;
using Content.Shared.Mech;
using Content.Shared.Mech.Components;
using Robust.Client.UserInterface;

namespace Content.Client.Mech;

public sealed partial class MechEquipmentRadialSystem : EntitySystem
{
    [Dependency] private IUserInterfaceManager _uiManager = default!;

    [SubscribeLocalEvent]
    private void OnToggleEquipmentAction(EntityUid uid, MechComponent component, MechToggleEquipmentEvent args)
    {
        if (args.Handled)
            return;

        var controller = _uiManager.GetUIController<MechEquipmentRadialUIController>();
        controller.OpenRadialMenu(component);
        args.Handled = true;
    }
}
