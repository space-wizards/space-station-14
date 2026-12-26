using Robust.Shared.GameStates;

namespace Content.Shared.Changeling.Components;

/// <summary>
/// Stores the horror's inventory prior to transformation.
/// Used to restore them to the appropriate spots when we turn back.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class ChangelingHorrorItemsComponent : Component
{
    /// <summary>
    /// A dictionary holding the items.
    /// </summary>
    [DataField]
    public Dictionary<string, EntityUid> LingSpaceItems = new();
}
