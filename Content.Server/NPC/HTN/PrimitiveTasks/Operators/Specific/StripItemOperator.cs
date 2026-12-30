using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Strip;

namespace Content.Server.NPC.HTN.PrimitiveTasks.Operators.Specific;

/// <summary>
/// Starts a strip DoAfter to take an item from the target's hand or inventory slot,
/// then tracks the DoAfter until it finishes or is canceled.
/// </summary>
public sealed partial class StripItemOperator : HTNOperator
{
    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private SharedDoAfterSystem _doAfterSystem = default!;
    [Dependency] private SharedInteractionSystem _interactionSystem = default!;
    [Dependency] private SharedStrippableSystem _strippableSystem = default!;

    /// <summary>
    /// Blackboard key containing the mob to strip.
    /// </summary>
    [DataField]
    public string TargetKey = NPCBlackboard.StripTarget;

    /// <summary>
    /// Blackboard key containing the inventory slot or hand name to strip from.
    /// </summary>
    [DataField]
    public string SlotKey = NPCBlackboard.StripSlot;

    /// <summary>
    /// Blackboard key for whether the strip target is a hand rather than an inventory slot.
    /// </summary>
    [DataField]
    public string HandKey = NPCBlackboard.StripIsHand;

    private const string CurrentDoAfter = "CurrentStripDoAfter";

    // Ensure that CurrentDoAfter doesn't exist as we enter this operator,
    // the code currently relies on the result of a TryGetValue.
    public override void Startup(NPCBlackboard blackboard)
    {
        blackboard.Remove<DoAfterId>(CurrentDoAfter);
    }

    public override void TaskShutdown(NPCBlackboard blackboard, HTNOperatorStatus status)
    {
        blackboard.Remove<DoAfterId>(CurrentDoAfter);
    }

    public override HTNOperatorStatus Update(NPCBlackboard blackboard, float frameTime)
    {
        var owner = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);

        // Handle an ongoing strip DoAfter.
        if (blackboard.TryGetValue<DoAfterId>(CurrentDoAfter, out var doAfterId, _entManager))
        {
            var status = _doAfterSystem.GetStatus(doAfterId, null);
            return status switch
            {
                DoAfterStatus.Running => HTNOperatorStatus.Continuing,
                DoAfterStatus.Finished => HTNOperatorStatus.Finished,
                _ => HTNOperatorStatus.Failed
            };
        }

        if (!blackboard.TryGetValue<EntityUid>(TargetKey, out var target, _entManager)
            || !blackboard.TryGetValue<string>(SlotKey, out var slot, _entManager)
            || !blackboard.TryGetValue<bool>(HandKey, out var isHand, _entManager))
        {
            return HTNOperatorStatus.Failed;
        }

        if (_entManager.Deleted(target)
            || !_entManager.HasComponent<TransformComponent>(target)
            || !_interactionSystem.InRangeUnobstructed(owner, target, SharedInteractionSystem.InteractionRange))
        {
            return HTNOperatorStatus.Failed;
        }

        if (!_strippableSystem.TryStartStripRemove(owner, target, slot, isHand, out var startedDoAfterId))
            return HTNOperatorStatus.Failed;

        blackboard.SetValue(CurrentDoAfter, startedDoAfterId.Value);
        return HTNOperatorStatus.Continuing;
    }
}
