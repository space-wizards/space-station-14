using Content.Shared.Clothing.EntitySystems;
using Content.Shared.Inventory;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.Clothing.Components;

/// <summary>
///     Allow players to change clothing sprite to any other clothing prototype.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true), AutoGenerateComponentPause]
[Access(typeof(SharedChameleonClothingSystem))]
public sealed partial class ChameleonClothingComponent : Component
{
    /// <summary>
    ///     Filter possible chameleon options by their slot flag.
    ///     Chameleon system will provide options that have any one of the flags
    ///     For Non-Clothing items, use PREVENTEQUIP flag.
    /// </summary>
    [DataField(required: true)]
    public SlotFlags Slot;

    /// <summary>
    ///     The currently selected EntityPrototype ID that chameleon item is trying to mimic.
    ///     Must be a validly chameleonable item or UI won't load. If null, copies itself.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntProtoId? CopyTarget = null;

    /// <summary>
    ///     Current user that wears chameleon clothing.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? User;

    /// <summary>
    ///     Filter possible chameleon options by a tag in addition to WhitelistChameleon.
    /// </summary>
    [DataField]
    public string? RequireTag;

    /// <summary>
    ///     Can this item have its prototype changed by a <see cref="ChameleonControllerOutfitSelectedEvent"/>?
    /// </summary>
    [DataField]
    public bool CanBeSetByController = true;

    /// <summary>
    ///     Show a verb for toggling the UI?
    /// </summary>
    [DataField]
    public bool ShowVerb = true;

    /// <summary>
    ///     Will component owner be affected by EMP pulses?
    /// </summary>
    [DataField]
    public bool AffectedByEmp = true;

    /// <summary>
    ///     Intensity of clothes change on EMP.
    ///     Can be interpreted as "How many times clothes will change every second?".
    ///     Useless without <see cref="AffectedByEmp"/> set to true.
    /// </summary>
    [DataField]
    public int EmpChangeIntensity = 7;

    /// <summary>
    ///     Should the EMP-change happen continuously, or only once?
    ///     (False = once, True = continuously)
    ///     Useless without <see cref="AffectedByEmp"/>
    /// </summary>
    [DataField]
    public bool EmpContinuous = true;

    /// <summary>
    ///     When should next EMP-caused appearance change happen?
    /// </summary>
    [AutoPausedField, DataField(customTypeSerializer: typeof(TimeOffsetSerializer))]
    public TimeSpan NextEmpChange = TimeSpan.Zero;

    /// <summary>
    /// Copy any access requirements the mimicked entity has (keeping anything that it started with).
    /// Requires AccessReaderComponent to be present on the entity.
    /// </summary>
    [DataField]
    public bool CopyAccessReader = false;

    /// <summary>
    /// A list of protoID's chosen from randomly to assign what this entity will initially start off looking like.
    /// </summary>
    /// <remarks>
    /// This method is chosen over just randomly choosing from *any* valid entity to allow for a more fine-tuned list of nonsuspicious entities.
    /// </remarks>
    [DataField]
    public List<EntProtoId>? InitialiseList;

    /// <summary>
    /// Copy the size of the item being mimicked?
    /// </summary>
    [DataField]
    public bool CopySize = false;
}

[Serializable, NetSerializable]
public sealed class ChameleonBoundUserInterfaceState : BoundUserInterfaceState
{
    public readonly SlotFlags Slot;
    public readonly string? SelectedId;
    public readonly string? RequiredTag;

    public ChameleonBoundUserInterfaceState(SlotFlags slot, string? selectedId, string? requiredTag)
    {
        Slot = slot;
        SelectedId = selectedId;
        RequiredTag = requiredTag;
    }
}

[Serializable, NetSerializable]
public sealed class ChameleonPrototypeSelectedMessage : BoundUserInterfaceMessage
{
    public readonly string SelectedId;

    public ChameleonPrototypeSelectedMessage(string selectedId)
    {
        SelectedId = selectedId;
    }
}

[Serializable, NetSerializable]
public enum ChameleonUiKey : byte
{
    Key
}
