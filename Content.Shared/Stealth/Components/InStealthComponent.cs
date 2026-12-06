using Robust.Shared.GameStates;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.Stealth.Components;

/// <summary>
/// Means the entity with this component is currently cloaked.
/// It caches stealth values from entities with <see cref="StealthComponent"/>.
/// It overlays a shader on the entity to give them an invisibility cloaked effect.
/// It also turns the entity invisible.
/// </summary>
[RegisterComponent, NetworkedComponent]
[AutoGenerateComponentState(fieldDeltas: true)]
[Access(typeof(StealthSystem))]
public sealed partial class InStealthComponent : Component
{
    /// <summary>
    /// If the entity previously had an interaction outline prior to cloaking.
    /// </summary>
    [DataField] // Only client cares about it, do not network
    public bool HadOutline;

    /// <summary>
    /// Last set level of visibility. The visual effect ranges from 1 (fully visible) and -1 (fully hidden). Values
    /// outside of this range simply act as a buffer for the visual effect (i.e., a delay before turning invisible).
    /// </summary>
    /// <remarks>
    /// To get the actual current visibility, use <see cref="StealthSystem.GetVisibility(EntityUid, InStealthComponent?)"/>
    /// If you don't have anything else updating the stealth, this will just stay at a constant value, which can be useful.
    /// </remarks>
    [DataField, AutoNetworkedField]
    [Access(typeof(StealthSystem), Other = AccessPermissions.None)]
    public float LastVisibility = 1f;

    /// <summary>
    /// Time at which <see cref="LastVisibility"/> was set. Null implies the entity is currently paused and not
    /// accumulating any visibility change.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField]
    public TimeSpan? LastUpdated;

    /// <summary>
    /// The actual variables for the stealth.
    /// </summary>
    [DataField, AutoNetworkedField]
    [AlwaysPushInheritance]
    public StealthData Data = new ();
}
