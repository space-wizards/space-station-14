using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Robust.Shared.GameStates;

namespace Content.Shared.Hands.Components;

/// <summary>
/// Entities afflicted by this component get stuck in hands and can't be removed!
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(PickupStatusEffectSystem))]
public sealed partial class PickupStickStatusEffectComponent : Component
{
    /// <summary>
    /// Popup played when the entity gets stuck.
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
/// Raised on the entity picking up something sticky.
/// </summary>
/// <seealso cref="PickupStickStatusEffectComponent"/>
[ByRefEvent]
public record struct GluedEffectAttemptEvent() : IInventoryRelayEvent
{
    public SlotFlags TargetSlots { get; } = SlotFlags.GLOVES;

    /// <summary>
    /// If true, the entity won't get stuck to the hand.
    /// </summary>
    public bool Cancelled;
}
