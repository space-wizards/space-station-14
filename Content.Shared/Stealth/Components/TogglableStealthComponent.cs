using Robust.Shared.GameStates;

namespace Content.Shared.Stealth.Components;

/// <summary>
/// Marks this entity as able to provide stealth to either itself or another entity.
/// Works via caching values in <see cref="InStealthComponent"/>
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
}
