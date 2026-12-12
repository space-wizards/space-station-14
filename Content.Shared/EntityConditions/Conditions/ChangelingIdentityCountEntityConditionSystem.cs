using Content.Shared.Changeling.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared.EntityConditions.Conditions;

/// <summary>
/// Handles <see cref="ChangelingIdentityCountCondition"/>.
/// </summary>
public sealed partial class ChangelingIdentityCountConditionSystem : EntityConditionSystem<ChangelingIdentityComponent, ChangelingIdentityCountCondition>
{
    protected override void Condition(Entity<ChangelingIdentityComponent> ent, ref EntityConditionEvent<ChangelingIdentityCountCondition> args)
    {
        var count = 0;
        foreach (var data in ent.Comp.ConsumedIdentities)
        {
            if ((!args.Condition.RequireDevour || data.GrantedDna) && !data.Starting)
                count++;
        }

        args.Result = count >= args.Condition.Count;
    }
}

/// <summary>
/// A condition that checks that the target is a changeling that has devoured X (Count) unique bodies.
/// </summary>
public sealed partial class ChangelingIdentityCountCondition : EntityConditionBase<ChangelingIdentityCountCondition>
{
    /// <summary>
    /// How many bodies need to have been devoured for this listing to become available.
    /// </summary>
    [DataField]
    public int Count;

    /// <summary>
    /// Whether the identities need to be devoured.
    /// </summary>
    [DataField]
    public bool RequireDevour;

    public override string EntityConditionGuidebookText(IPrototypeManager prototype)
    {
        return Loc.GetString("entity-condition-guidebook-changeling-count-condition", ("requireDevour", RequireDevour), ("count", Count));
    }
}
