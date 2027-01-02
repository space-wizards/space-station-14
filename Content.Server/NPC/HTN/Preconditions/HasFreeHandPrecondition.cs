using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using JetBrains.Annotations;

namespace Content.Server.NPC.HTN.Preconditions;

/// <summary>
/// Returns true if the NPC has at least one empty hand.
/// </summary>
[UsedImplicitly]
public sealed partial class HasFreeHandPrecondition : HTNPrecondition
{
    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private SharedHandsSystem _handsSystem = default!;

    public override bool IsMet(NPCBlackboard blackboard)
    {
        var owner = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);

        if (!_entManager.TryGetComponent<HandsComponent>(owner, out var hands))
            return false;

        return _handsSystem.GetEmptyHandCount((owner, hands)) > 0;
    }
}
