using System.Diagnostics.CodeAnalysis;
using Content.Shared.DoAfter;
using Content.Shared.Mech.Components;
using Content.Shared.Popups;
using Content.Shared.Vehicle.Systems;
using Content.Shared.Whitelist;

namespace Content.Shared.Mech.Systems;

/// <summary>
/// Provides shared logic for installing mech equipment and modules.
/// </summary>
public abstract partial class BaseMechInstallSystem : EntitySystem
{
    [Dependency] protected SharedDoAfterSystem _doAfter = default!;
    [Dependency] protected SharedPopupSystem _popup = default!;
    [Dependency] protected EntityWhitelistSystem _whitelistSystem = default!;
    [Dependency] protected VehicleSystem _vehicle = default!;
    [Dependency] protected MechSystem _mech = default!;

    [Dependency] protected EntityQuery<MechComponent> _mechQuery = default!;

    /// <summary>
    /// Checks whether equipment can be installed into the target mech.
    /// </summary>
    protected bool TryPrepareInstall(EntityUid user, EntityUid target, [NotNullWhen(true)] out MechComponent? mechComp)
    {
        return _mechQuery.TryComp(target, out mechComp) &&
               mechComp.State == MechState.Normal &&
               user != _vehicle.GetOperatorOrNull(target) &&
               _mech.CanServiceMech(target, user);
    }

    /// <summary>
    /// Starts the common DoAfter for installing mech equipment.
    /// </summary>
    protected void StartInstallDoAfter(EntityUid user, EntityUid item, EntityUid mech, float duration,
        SimpleDoAfterEvent installEvent, string popupMessage)
    {
        _popup.PopupEntity(popupMessage, mech);

        var doAfterArgs = new DoAfterArgs(EntityManager, user, duration, installEvent, item, target: mech, used: item)
        {
            BreakOnMove = true,
        };

        _doAfter.TryStartDoAfter(doAfterArgs);
    }
}
