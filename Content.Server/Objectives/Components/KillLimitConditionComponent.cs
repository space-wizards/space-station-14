using Content.Server.Objectives.Systems;
using Content.Shared.Destructible.Thresholds;

namespace Content.Server.Objectives.Components;

/// <summary>
/// Requires that a player doesn't kill more than a set number of characters, or it fails.
/// </summary>
[RegisterComponent, Access(typeof(KillLimitConditionSystem))]
public sealed partial class KillLimitConditionComponent : Component
{
    /// <summary>
    /// Tracker for the entities that are considered killed by the owner of the objective.
    /// </summary>
    [DataField]
    public HashSet<EntityUid> KillList = new();

    /// <summary>
    /// The number of kills.
    /// </summary>
    // TODO: This is tracked independently to KillList, in case a killed entity gets deleted. Could be replaced with entity references.
    [DataField]
    public int KillCount = 0;

    /// <summary>
    /// The number of kills that are permissible for this condition; set upon the objective being assigned.
    /// </summary>
    [DataField]
    public int PermissibleKillCount;

    /// <summary>
    /// The min/max roll for permissible kills for this objective.
    /// </summary>
    [DataField]
    public MinMax KillLimit = new(5, 5);

    /// <summary>
    /// If true, an entity that gets revived will be removed from the kill limit tracker.
    /// </summary>
    [DataField]
    public bool AllowReviving = true;

    /// <summary>
    /// The title of the objective. Takes the kill limit as input as "limit".
    /// </summary>
    [DataField]
    public LocId ObjectiveTitle = "objective-condition-kill-limit-title";

    /// <summary>
    /// The title of the objective. Takes the kill limit as input as "limit", and kill count as "value".
    /// </summary>
    [DataField]
    public LocId ObjectiveDescription = "objective-condition-kill-limit-description";
}
