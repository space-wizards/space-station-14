using Robust.Shared.GameStates;

namespace Content.Shared.Gravity;

/// <summary>
/// This Component allows a target to be considered "weightless" when Weightless is true. Without this component, the
/// target will never be weightless.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class GravityAffectedComponent : Component
{
    /// <summary>
    /// If true, this entity will be considered "weightless"
    /// </summary>
    /// <remarks>
    /// Almost every entity isn't weightless: anything static (so a good 90+% of entities) or on a grid with gravity.
    /// </remarks>
    [ViewVariables, AutoNetworkedField]
    public bool Weightless;
}
