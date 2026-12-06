using Robust.Shared.GameStates;

namespace Content.Shared.Trigger.Components.Conditions;

/// <summary>
/// Checks if the entity (or the user if <see cref="TargetUser"/> is true) is powered.
/// Cancels the trigger otherwise.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class PoweredTriggerConditionComponent : BaseTriggerConditionComponent
{
    /// <summary>
    /// If true, checks the trigger's user instead of the entity itself.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool TargetUser = false;
}
