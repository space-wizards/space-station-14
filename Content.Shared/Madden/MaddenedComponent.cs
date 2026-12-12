namespace Content.Shared.Madden;

/// <summary>
/// Component to keep track of which entities are a Maddened antag.
/// </summary>
[RegisterComponent]
public sealed partial class MaddenedComponent : Component
{
    [ViewVariables]
    public bool IsMaddened;

    [ViewVariables]
    public TimeSpan? LastUnmaddened = null;
}
