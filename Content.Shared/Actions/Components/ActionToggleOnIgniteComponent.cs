using Robust.Shared.GameStates;

namespace Content.Shared.Actions.Components;

/// <summary>
/// Means this action will toggle itself on/off when the holder is set on fire.
/// Can be used alongside <see cref="ActionRequirementsComponent"/> and <see cref="OnFireCondition"/>
/// to keep you from toggling it back on for the duration.
/// </summary>
[RegisterComponent, NetworkedComponent, Access(typeof(ActionToggleOnIgniteSystem))]
[AutoGenerateComponentState]
public sealed partial class ActionToggleOnIgniteComponent : Component
{
    /// <summary>
    /// Whether the action should be toggled on or off when on fire.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Toggle;

    /// <summary>
    /// Whether the action should start cooldown when toggled by this component.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool StartCooldown = true;
}
