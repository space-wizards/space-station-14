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
    /// The actual variables for the stealth.
    /// </summary>
    [DataField, AutoNetworkedField]
    [AlwaysPushInheritance]
    public StealthData Data = new();

    /// <summary>
    /// Whether this component takes priority over other sources of stealth.
    /// If several sources grant stealth, it will override all other.
    /// If several sources have priority, the first will be picked instead.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Prioritized;
}
