using Content.Shared.Mech.Systems;
using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.Containers;
using Robust.Shared.GameStates;

namespace Content.Shared.Mech.Components;

/// <summary>
/// A large, pilotable machine that has equipment that is
/// powered via an internal battery.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MechSystem))]
public sealed partial class MechComponent : Component
{
    /// <summary>
    /// The current state of the mech.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public MechState State = MechState.Normal;

    /// <summary>
    /// The sound to play when the mech breaks.
    /// </summary>
    [DataField]
    public SoundSpecifier? BrokenSound;

    /// <summary>
    /// The current selected equipment of the mech.
    /// If null, the mech is using just its fists.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public EntityUid? CurrentSelectedEquipment;

    /// <summary>
    /// The maximum amount of equipment items that can be installed in the mech
    /// </summary>
    [DataField]
    public int MaxEquipmentAmount = 3;

    /// <summary>
    /// A whitelist for inserting equipment items.
    /// </summary>
    [DataField]
    public EntityWhitelist? EquipmentWhitelist;

    /// <summary>
    /// A container for storing the equipment entities.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public Container EquipmentContainer = default!;

    [ViewVariables]
    public readonly string EquipmentContainerId = "mech-equipment-container";

    /// <summary>
    /// How long it takes to pull out the battery.
    /// </summary>
    [DataField]
    public float BatteryRemovalDelay = 2;

    #region Visualizer States
    [DataField]
    public string? BaseState;

    [DataField]
    public string? OpenState;

    [DataField]
    public string? BrokenState;
    #endregion
}
