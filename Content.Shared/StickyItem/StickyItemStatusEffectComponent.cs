using Content.Shared.Inventory;
using Robust.Shared.GameStates;

namespace Content.Shared.StickyItem;

/// <summary>
/// Items with this component are stuck to the hand and can't be dropped!
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(StickyItemStatusEffectSystem))]
public sealed partial class StickyItemStatusEffectComponent : Component
{
    /// <summary>
    /// Popup played when failing to remove the item.
    /// </summary>
    /// <value> Parameters passed in:
    /// <list type="bullet">
    ///     <item><c>item</c> - The item that's stuck.</item>
    /// </list>
    /// </value>
    [DataField]
    public LocId FailedAttempt = "status-effect-sticky-item-generic";
}

/// <summary>
/// Raised on an entity to determine if it can drop a glued item.
/// </summary>
[ByRefEvent]
public record struct GluedEffectAttemptEvent() : IInventoryRelayEvent
{
    public SlotFlags TargetSlots { get; } = SlotFlags.GLOVES;

    /// <summary>
    /// If true, prevents the effect from being applied.
    /// </summary>
    public bool Cancelled;
}
