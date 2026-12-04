using Content.Client.Mech.Ui;
using Content.Shared.Mech;
using Content.Shared.Mech.Components;
using Robust.Client.UserInterface;

namespace Content.Client.Mech;

public sealed partial class MechEquipmentRadialSystem : EntitySystem
{
    [Dependency] private IUserInterfaceManager _uiManager = default!;

    [SubscribeLocalEvent]
    private void OnOpenEquipmentRadial(Entity<MechComponent> ent, ref MechOpenEquipmentRadialEvent args)
    {
        var controller = _uiManager.GetUIController<MechEquipmentRadialUIController>();
        controller.OpenRadialMenu(ent.Owner);
    }
}
