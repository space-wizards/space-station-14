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
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
[Access(typeof(SharedChameleonItemSystem))]
public sealed partial class ChameleonItemComponent : Component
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

    /// <summary>
    /// Spawn an entity to copy sprites from.
    /// Entities that use their own visualisers that cause post-spawning sprite modifications can be chameleoned reliably using just the prototype
    /// If true, spawn a copy of the entity we are chameleoning in nullspace temporarily to copy the sprite of.
    /// </summary>
    [DataField]
    public bool SpawnEntity = false;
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
