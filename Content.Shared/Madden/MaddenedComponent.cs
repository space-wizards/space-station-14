using Robust.Shared.GameStates;

namespace Content.Shared.Madden;

/// <summary>
/// Component to keep track of which entities are a Maddened antag.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MaddenedComponent : Component
{
    [ViewVariables, AutoNetworkedField]
    public bool IsMaddened;

    [ViewVariables, AutoNetworkedField]
    public TimeSpan? LastMaddened = null;
}
