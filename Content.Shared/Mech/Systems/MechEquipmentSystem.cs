using Content.Shared.Interaction;
using Content.Shared.Mech.Equipment.Components;

namespace Content.Shared.Mech.Systems;

/// <summary>
/// Handles the insertion of mech equipment into mechs.
/// </summary>
public sealed partial class MechEquipmentSystem : BaseMechInstallSystem
{
    [SubscribeLocalEvent]
    private void OnUsed(EntityUid uid, MechEquipmentComponent component, AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target == null)
            return;

        var mech = args.Target.Value;
        if (!TryPrepareInstall(args.User, mech, out var mechComp))
            return;

        if (mechComp.EquipmentContainer.ContainedEntities.Count >= mechComp.MaxEquipmentAmount)
            return;

        if (_whitelistSystem.IsWhitelistFail(mechComp.EquipmentWhitelist, args.Used))
            return;

        StartInstallDoAfter(args.User, uid, mech, component.InstallDuration, new InsertEquipmentEvent(),
            Loc.GetString("mech-equipment-begin-install", ("item", uid)));
    }

    [SubscribeLocalEvent]
    private void OnInsertEquipment(EntityUid uid, MechEquipmentComponent component, InsertEquipmentEvent args)
    {
        if (args.Handled || args.Cancelled || args.Args.Target == null)
            return;

        var target = args.Args.Target.Value;
        if (!TryPrepareInstall(args.Args.User, target, out var mech) ||
            !_mech.TryInsertEquipment(target, uid, mech, component))
            return;

        _popup.PopupEntity(Loc.GetString("mech-equipment-finish-install", ("item", uid)), target);

        args.Handled = true;
    }
}
