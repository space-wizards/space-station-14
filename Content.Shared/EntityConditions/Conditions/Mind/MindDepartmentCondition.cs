using Content.Shared.Mind;
using Content.Shared.Roles;
using Content.Shared.Roles.Jobs;
using Robust.Shared.Prototypes;

namespace Content.Shared.EntityConditions.Conditions.Mind;

public sealed partial class MindDepartmentEntityConditionSystem : EntityConditionSystem<MindComponent, MindDepartmentCondition>
{
    [Dependency] private SharedJobSystem _jobs = default!;

    protected override void Condition(Entity<MindComponent> entity, ref EntityConditionEvent<MindDepartmentCondition> args)
    {
        _jobs.MindTryGetJob(entity.Owner, out var job);

        if (args.Condition.Blacklist != null && job != null)
        {
            foreach (var department in ProtoMan.EnumeratePrototypes<DepartmentPrototype>())
            {
                if (department.Roles.Contains(job.ID) && args.Condition.Blacklist.Contains(department.ID))
                    return;
            }
        }

        if (args.Condition.Whitelist != null)
        {
            var found = false;

            if (job != null)
            {
                foreach (var department in ProtoMan.EnumeratePrototypes<DepartmentPrototype>())
                {
                    if (!department.Roles.Contains(job.ID)
                        || !args.Condition.Whitelist.Contains(department.ID))
                        continue;

                    found = true;
                    break;
                }
            }

            if (!found)
                return;
        }

        args.Result = true;
    }
}

/// <summary>
/// Allows a store entry to be filtered out based on the user's job.
/// Supports both blacklists and whitelists.
/// </summary>
public sealed partial class MindDepartmentCondition : EntityConditionBase<MindDepartmentCondition>
{
    /// <summary>
    /// A whitelist of department prototypes that can purchase this listing. Only one needs to be found.
    /// </summary>
    [DataField]
    public HashSet<ProtoId<DepartmentPrototype>>? Whitelist;

    /// <summary>
    /// A blacklist of department prototypes that can purchase this listing. Only one needs to be found.
    /// </summary>
    [DataField]
    public HashSet<ProtoId<DepartmentPrototype>>? Blacklist;

    public override string EntityConditionGuidebookText(IPrototypeManager prototype)
    {
        return ""; // TODO
    }
}
