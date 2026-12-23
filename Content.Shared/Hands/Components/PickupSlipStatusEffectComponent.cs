using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Robust.Shared.GameStates;

namespace Content.Shared.Hands.Components;

/// <summary>
/// Entities afflicted by this status refused to be picked up.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(PickupStatusEffectSystem))]
public sealed partial class PickupSlipStatusEffectComponent : Component
{
    /// <summary>
    /// Velocity the item will be thrown at.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float SlipStrength = 10.0f;

    /// <summary>
    /// Popup played when the entity slips away.
    /// </summary>
    /// <value> Parameters passed in:
    /// <list type="bullet">
    ///     <item><c>entity</c> - The entity slipping.</item>
    ///     <item><c>container</c> - The entity it's slipping from.</item>
    /// </list>
    /// </value>
    [DataField]
    public LocId SlippedPopup = "container-slip-status-effect";
}

/// <summary>
/// Raised on the entity picking up something slippery.
/// </summary>
/// <seealso cref="PickupSlipStatusEffectComponent"/>
[ByRefEvent]
public record struct LubedEffectAttemptEvent() : IInventoryRelayEvent
{
    public SlotFlags TargetSlots { get; } = SlotFlags.GLOVES;

    /// <summary>
    /// If true, prevents the effect from being applied.
    /// </summary>
    public bool Cancelled;
}
