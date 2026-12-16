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
    public Dictionary<Direction, Vector2> Offsets = new();

    [DataField]
    public EntProtoId SpawnId = "EffectColdBreath";

    [DataField]
    public float MaxTemperature = 260;

    [DataField]
    public string? BlockedSlot = "mask";
}
