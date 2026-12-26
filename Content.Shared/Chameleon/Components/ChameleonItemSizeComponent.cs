using Content.Shared.Chameleon.Systems;
using Content.Shared.Item;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Chameleon.Components;

/// <summary>
/// Copies Item size of the mimicked item. If the chameleoning entity is not itself an item, this component does nothing.
/// Requires <see cref="ChameleonItemComponent"/> and <see cref="ItemComponent"/>
/// </summary>

[RegisterComponent, NetworkedComponent]
[Access(typeof(SharedChameleonItemSystem))]
public sealed partial class ChameleonItemSizeComponent : Component
{
    /// <summary>
    /// The size to default to if the mimicked item does not have a size
    /// </summary>
    public ProtoId<ItemSizePrototype> NonItemSize = "Colossal";
}
