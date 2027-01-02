using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared.EntityConditions.Conditions.Body;

public sealed partial class SpeciesEntityConditionSystem : EntityConditionSystem<HumanoidProfileComponent, SpeciesCondition>
{
    protected override void Condition(Entity<HumanoidProfileComponent> ent, ref EntityConditionEvent<SpeciesCondition> args)
    {
        if (args.Condition.Blacklist != null
            && args.Condition.Blacklist.Contains(ent.Comp.Species))
            return;

        if (args.Condition.Whitelist != null
            && !args.Condition.Whitelist.Contains(ent.Comp.Species))
            return;

        args.Result = true;
    }
}

/// <summary>
/// Filters an entity based on its species.
/// </summary>
/// <remarks>
/// It's usually better to rely on organs instead, especially for reagent effect conditions.
/// </remarks>
public sealed partial class SpeciesCondition : EntityConditionBase<SpeciesCondition>
{
    /// <summary>
    /// A whitelist of species that can purchase this listing.
    /// </summary>
    [DataField]
    public HashSet<ProtoId<SpeciesPrototype>>? Whitelist;

    /// <summary>
    /// A blacklist of species that cannot purchase this listing.
    /// </summary>
    [DataField]
    public HashSet<ProtoId<SpeciesPrototype>>? Blacklist;

    public override string EntityConditionGuidebookText(IPrototypeManager prototype)
    {
        return ""; // TODO
    }
}
