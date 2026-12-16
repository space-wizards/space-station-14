using System.Numerics;
using Robust.Shared.Prototypes;

namespace Content.Server.Body.Components;

/// <summary>
/// This is used for...
/// </summary>
[RegisterComponent]
public sealed partial class ExhaleVisualsComponent : Component
{
    [DataField]
    public Dictionary<Direction, Vector2> Offsets;

    [DataField]
    public EntProtoId SpawnId;

    [DataField]
    public float? MaxTemperature;

    [DataField]
    public string? BlockedSlot;
}
