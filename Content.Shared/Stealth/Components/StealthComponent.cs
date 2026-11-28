using Robust.Shared.GameStates;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.Stealth.Components;

/// <summary>
/// Add this component to an entity that you want to be cloaked.
/// It overlays a shader on the entity to give them an invisibility cloaked effect.
/// It also turns the entity invisible.
/// </summary>
[RegisterComponent, NetworkedComponent]
[AutoGenerateComponentState]
[Access(typeof(StealthSystem))]
public sealed partial class StealthComponent : Component
{
    /// <summary>
    /// Whether or not the stealth effect should currently be applied.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Enabled = true;

    /// <summary>
    /// The creature will continue invisible at death.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool EnabledOnDeath = true;

    /// <summary>
    /// Whether this stealth affects the entity this component belongs to.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Innate = true;

    /// <summary>
    /// Minimum visibility before the entity becomes unexaminable (and thus no longer appears on context menus).
    /// </summary>
    [DataField, AutoNetworkedField]
    public float ExamineThreshold = 0.5f;

    /// <summary>
    /// Minimum visibility. Note that the visual effect caps out at -1, but this value is allowed to be larger or smaller.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float MinVisibility = -1f;

    /// <summary>
    /// Maximum visibility. Note that the visual effect caps out at +1, but this value is allowed to be larger or smaller.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float MaxVisibility = 1.5f;

    /// <summary>
    /// The frequency of the shimmer effect. 0 disables the shimmering, leaving only a static distortion.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float ShimmerFrequency = 1f;

    /// <summary>
    /// Whether the visibility of the target entity should change based on movement.
    /// </summary>
    [DataField]
    public bool ChangeOnMovement = true;

    /// <summary>
    /// Rate that effects how fast an entity's visibility passively changes.
    /// </summary>
    [DataField]
    public float PassiveVisibilityRate = -0.15f;

    /// <summary>
    /// Rate for movement induced visibility changes. Scales with distance moved.
    /// </summary>
    [DataField]
    public float MovementVisibilityRate = 0.2f;
}
