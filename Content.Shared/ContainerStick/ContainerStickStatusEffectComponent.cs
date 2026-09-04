using Content.Shared.Inventory;
using Robust.Shared.Containers;
using Robust.Shared.GameStates;

namespace Content.Shared.ContainerStick;

/// <summary>
/// Entities afflicted by this component get stuck in containers and can't be removed!
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(ContainerStickStatusEffectSystem))]
public sealed partial class ContainerStickStatusEffectComponent : Component
{
    /// <summary>
    /// If true, the check in <see cref="ContainerGettingRemovedAttemptEvent"/> is skipped.
    /// </summary>
    /// <remarks>Used so that an entity attempting to pick up a stuck item can be checked for <see cref="ContainerStickImmuneComponent"/>.</remarks>
    [ViewVariables]
    public bool ForcePickup;
}

/// <summary>
/// Raised on the containing entity and the entity picking up something sticky.
/// </summary>
/// <seealso cref="ContainerStickStatusEffectComponent"/>
[ByRefEvent]
public record struct UnstickAttemptEvent() : IInventoryRelayEvent
{
    public SlotFlags TargetSlots { get; } = SlotFlags.GLOVES;

    /// <summary>
    /// If true, the entity will be released from the container.
    /// </summary>
    public bool Unstick;
}
