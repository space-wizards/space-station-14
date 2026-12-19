using Robust.Shared.GameStates;

namespace Content.Shared.Interaction.Components;

/// <summary>
/// Entities with this component can't be removed from their container.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class UnremoveableComponent : Component
{
    /// <summary>
    /// If this is true then unremovable items that are removed from inventory are deleted (typically from corpse gibbing).
    /// Items within unremovable containers are not deleted when removed.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool DeleteOnDrop = true;

    [DataField, AutoNetworkedField]
    public bool BecomeRemoveableOnDrop = true;
}
