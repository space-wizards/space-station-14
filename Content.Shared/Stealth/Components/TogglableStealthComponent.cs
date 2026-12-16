using Robust.Shared.GameStates;

namespace Content.Shared.Stealth.Components;

/// <summary>
/// Means this entity's <see cref="StealthComponent"/> can be toggled via things such as <see cref="ItemToggleComponent"/>.
/// </summary>
[RegisterComponent, NetworkedComponent]
[AutoGenerateComponentState]
[Access(typeof(StealthSystem))]
public sealed partial class TogglableStealthComponent : Component
{
    /// <summary>
    /// Whether stealth should be toggled via <see cref="ItemToggleComponent"/> and <see cref="ItemToggledEvent"/>
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool ItemToggle = true;

    /// <summary>
    /// Whether stealth should be toggled via <see cref="ActionToggledEvent"/>.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool ActionToggle;
}
