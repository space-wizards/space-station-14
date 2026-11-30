using Robust.Shared.GameStates;

namespace Content.Shared.Stealth.Components;

/// <summary>
/// Marks this entity as able to provide stealth to either itself or another entity.
/// Works via caching values in <see cref="InStealthComponent"/>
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
    /// The creature will continue being invisible at death.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool EnabledOnDeath = true;

    /// <summary>
    /// Whether this stealth affects the entity this component belongs to.
    /// If false, it instead applies to other entities.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Innate = true;

    /// <summary>
    /// Minimum visibility before the entity becomes unexaminable (and thus no longer appears on context menus).
    /// </summary>
    [DataField, AutoNetworkedField]
    public float ExamineThreshold = 0.5f;

    /// <summary>
    /// Localization string for how you'd like to describe this effect.
    /// </summary>
    [DataField]
    public LocId? ExaminedDesc = "stealth-visual-effect";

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
    /// Forced visibility to be granted by this component.
    /// Applies to the entity if <see cref="ChangeOnMovement"/> is false.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float? Visibility;

    /// <summary>
    /// Whether the visibility of the target entity should change based on movement.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool ChangeOnMovement = true;

    /// <summary>
    /// Rate that effects how fast an entity's visibility passively changes.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float PassiveVisibilityRate = -0.15f;

    /// <summary>
    /// Rate for movement induced visibility changes. Scales with distance moved.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float MovementVisibilityRate = 0.2f;

    /// <summary>
    /// Whether this component takes priority over other sources of stealth.
    /// If several sources grant stealth, it will override all other.
    /// If several sources have priority, the first will be picked instead.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Prioritized;
}
