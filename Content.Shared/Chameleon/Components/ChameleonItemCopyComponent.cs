using Content.Shared.Chameleon.Systems;
using Robust.Shared.GameStates;
using Content.Shared.Whitelist;

namespace Content.Shared.Chameleon.Components;

/// <summary>
/// Allows the chameleon item to mimic something that is clicked on.
/// Requires <see cref="ChameleonItemComponent"/>
/// </summary>

[RegisterComponent, NetworkedComponent]
[Access(typeof(SharedChameleonItemSystem))]
public sealed partial class ChameleonItemCopyComponent : Component
{
    /// <summary>
    /// Only copy items that are considered "valid" (EG: Match SlotFlag and tags)
    /// If false, copies anything per the Whitelist and Blacklist regardless of tags/slotflags.
    /// </summary>
    [DataField]
    public bool OnlyValid = true;

    /// <summary>
    /// Further whitelist of items to mimic
    /// </summary>
    [DataField]
    public EntityWhitelist? Whitelist;

    /// <summary>
    /// Further blacklist of entities to not mimic.
    /// </summary>
    [DataField]
    public EntityWhitelist? Blacklist;
}
