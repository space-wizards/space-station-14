using System.Numerics;

namespace Content.Server.Body.Components;

/// <summary>
/// This is used for...
/// </summary>
[RegisterComponent]
public sealed partial class ExhaleVisualsComponent : Component
{
    [DataField]
    public Dictionary<Direction, Vector2> Offsets;
}
