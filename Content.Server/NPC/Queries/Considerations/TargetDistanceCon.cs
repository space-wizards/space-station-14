namespace Content.Server.NPC.Queries.Considerations;

/// <summary>
/// Returns linearly from 0f to 1f, with 0 being adjacent and 1 at the edge of <see cref="NPCBlackboard.GetVisionRadiusKey"/>.
/// </summary>
public sealed partial class TargetDistanceCon : UtilityConsideration
{
    /// <summary>
    /// Blackboard key to use for the maximum distance.
    /// If null, vision is used.
    /// </summary>
    [DataField]
    public string? DistanceKey;
}
