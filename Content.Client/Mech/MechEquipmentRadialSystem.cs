using Content.Client.Mech.Ui;
using Content.Shared.Mech;
using Content.Shared.Mech.Components;
using Robust.Client.UserInterface;

namespace Content.Client.Mech;

public sealed partial class MechEquipmentRadialSystem : EntitySystem
{
    [Dependency] private IUserInterfaceManager _uiManager = default!;

    [SubscribeLocalEvent]
    private void OnToggleEquipmentAction(Entity<MechComponent> mech, ref MechToggleEquipmentEvent args)
    {
        if (args.Handled)
            return;

        var controller = _uiManager.GetUIController<MechEquipmentRadialUIController>();
        controller.OpenRadialMenu(mech);
        args.Handled = true;
    }
}
