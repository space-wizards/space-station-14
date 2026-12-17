using Content.Shared.Chameleon.Systems;
using Content.Shared.Inventory;
using Content.Shared.Whitelist;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.Chameleon.Components;

/// <summary>
///     Allow players to change an entity's sprite with any other sprite from a list.
/// </summary>
/// <remarks>
///     Will copy the state of the entity as it is in the sprite component in the prototype,
///     this means entities that use visualisers to modify sprites after spawning will not be copied.
/// </remarks>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
[Access(typeof(SharedChameleonItemSystem))]
public sealed partial class ChameleonItemComponent : Component
{
    /// <summary>
    ///     Filter possible chameleon options by their slot flag.
    ///     Chameleon system will provide options that have any one of the flags
    ///     For Non-Clothing items, use PREVENTEQUIP flag.
    /// </summary>
    [DataField(required: true), AutoNetworkedField]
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
    ///     Filter possible chameleon options in addition to WhitelistChameleon.
    /// </summary>
    [DataField]
    public EntityWhitelist? Whitelist;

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
}

[Serializable, NetSerializable]
public sealed class ChameleonBoundUserInterfaceState : BoundUserInterfaceState
{
    public readonly SlotFlags Slot;
    public readonly string? SelectedId;
    public readonly EntityWhitelist? Whitelist;

    public ChameleonBoundUserInterfaceState(SlotFlags slot, string? selectedId, EntityWhitelist? whitelist)
    {
        Slot = slot;
        SelectedId = selectedId;
        Whitelist = whitelist;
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
