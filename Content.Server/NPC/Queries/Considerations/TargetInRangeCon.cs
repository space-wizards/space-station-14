namespace Content.Server.NPC.Queries.Considerations;

/// <summary>
/// Returns a bool score, with 1 for entities in range and 0 for out of range.
/// </summary>
public sealed partial class TargetInRangeCon : UtilityConsideration
{
    /// <summary>
    /// Blackboard key to use for the maximum distance.
    /// If null, vision is used.
    /// </summary>
    [DataField]
    public string? DistanceKey;
}
