using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Robust.Shared.GameStates;

namespace Content.Shared.Hands.Components;

/// <summary>
/// Entities afflicted by this component get stuck in containers and can't be removed!
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(PickupStatusEffectSystem))]
public sealed partial class PickupStickStatusEffectComponent : Component
{
    /// <summary>
    /// Popup played when the entity slips out of its container.
    /// </summary>
    /// <value> Parameters passed in:
    /// <list type="bullet">
    ///     <item><c>entity</c> - The entity sticking.</item>
    ///     <item><c>container</c> - The entity it's sticking to.</item>
    /// </list>
    /// </value>
    [DataField]
    public LocId StuckPopup = "container-stick-status-effect";
}

/// <summary>
/// Raised on the containing entity and the entity picking up something sticky.
/// </summary>
/// <seealso cref="PickupStickStatusEffectComponent"/>
[ByRefEvent]
public record struct GluedEffectAttemptEvent() : IInventoryRelayEvent
{
    public SlotFlags TargetSlots { get; } = SlotFlags.GLOVES;

    /// <summary>
    /// If true, the entity will be released from the container.
    /// </summary>
    public bool Cancelled;
}
