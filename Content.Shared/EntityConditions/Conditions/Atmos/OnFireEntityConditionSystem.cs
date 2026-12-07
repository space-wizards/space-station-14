using Content.Shared.Atmos.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared.EntityConditions.Conditions.Atmos;

/// <summary>
/// A condition which passes if the specified entity is on fire, optionally specifying the fire stacks.
/// </summary>
public sealed partial class OnFireEntityConditionSystem : EntityConditionSystem<FlammableComponent, OnFireCondition>
{
    /// <inheritdoc/>
    protected override void Condition(Entity<FlammableComponent> entity, ref EntityConditionEvent<OnFireCondition> args)
    {
        // If not on fire, you're not on fire. Wow!
        if (!entity.Comp.OnFire)
        {
            args.Result = entity.Comp.OnFire;
            return;
        }

        var stacks = entity.Comp.FireStacks;

        args.Result = (args.Condition.MinInclusive && stacks >= args.Condition.MinFireStacks || stacks > args.Condition.MinFireStacks) &&
                      (args.Condition.MaxInclusive && stacks <= args.Condition.MaxFireStacks || stacks < args.Condition.MaxFireStacks);
    }
}

/// <inheritdoc cref="EntityCondition"/>
public sealed partial class OnFireCondition : EntityConditionBase<OnFireCondition>
{
    /// <summary>
    /// Minimum fire stacks to pass this condition.
    /// The entity still must be <see cref="FlammableComponent.OnFire"/>
    /// </summary>
    [DataField]
    public float MinFireStacks = 0f;

    /// <summary>
    /// Whether to include the minimum number.
    /// </summary>
    [DataField]
    public bool MinInclusive;

    /// <summary>
    /// Maximum fire stacks to pass this condition.
    /// </summary>
    [DataField]
    public float MaxFireStacks = float.PositiveInfinity;

    /// <summary>
    /// Whether to include the maximum number.
    /// </summary>
    [DataField]
    public bool MaxInclusive;

    /// <inheritdoc/>
    public override string EntityConditionGuidebookText(IPrototypeManager prototype)
    {
        return Loc.GetString("entity-condition-guidebook-on-fire-condition", ("inverted", Inverted));
    }
}
