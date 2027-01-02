namespace Content.Server.NPC.HTN.Preconditions;

/// <summary>
/// Checks the <see cref="TransformComponent.Anchored"/> state of the owner.
/// </summary>
public sealed partial class AnchoredPrecondition : HTNPrecondition
{
    [Dependency] private IEntityManager _entManager = default!;

    /// <summary>
    /// Condition returns true when the anchored state matches.
    /// </summary>
    [DataField]
    public bool IsAnchored = true;

    public override bool IsMet(NPCBlackboard blackboard)
    {
        return blackboard.TryGetValue(NPCBlackboard.Owner, out EntityUid owner, _entManager)
               && _entManager.GetComponent<TransformComponent>(owner).Anchored == IsAnchored;
    }
}
