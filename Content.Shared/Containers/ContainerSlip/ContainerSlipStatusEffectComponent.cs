using Content.Shared.Inventory;
using Robust.Shared.Containers;
using Robust.Shared.GameStates;

namespace Content.Shared.Containers.ContainerSlip;

/// <summary>
/// Entities afflicted by this component refused to be placed in containers (like hands!).
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(ContainerSlipStatusEffectSystem))]
public sealed partial class ContainerSlipStatusEffectComponent : Component
{
    /// <summary>
    /// The velocity the lubed item will be thrown at.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float SlipStrength = 10.0f;

    /// <summary>
    /// Popup played when the entity slips out of its container.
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
/// Raised on the containing entity and the entity picking up something slippery.
/// </summary>
/// <seealso cref="ContainerSlipStatusEffectComponent"/>
[ByRefEvent]
public record struct LubedEffectAttemptEvent() : IInventoryRelayEvent
{
    public SlotFlags TargetSlots { get; } = SlotFlags.GLOVES;

    /// <summary>
    /// If true, prevents the effect from being applied.
    /// </summary>
    public bool Cancelled;
}
