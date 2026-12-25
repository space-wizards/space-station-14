using Content.Shared.EntityTable.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Shared.EntityTable.EntitySelectors;

public enum RandomEntitySelectorType
{
    Any,
    Item,
    Mob,
    AngryMob,
    Pet,
}

/// <summary>
/// Selects a random entity prototype matching a component-based category.
/// </summary>
public sealed partial class RandomEntitySelector : EntityTableSelector
{
    [DataField(required: true)]
    public RandomEntitySelectorType EntityType;

    /// <summary>
    /// Candidates that contain any of these components are excluded from the selection.
    /// </summary>
    /// <remarks>
    /// Matched by component name, since the component types may live in the server/client
    /// assemblies rather than shared.
    /// </remarks>
    [DataField]
    public HashSet<CompName> ExcludeComponents = [];

    /// <summary>
    /// Candidates that do not contain all of these components are excluded from the selection.
    /// </summary>
    /// <remarks>
    /// Matched by component name, since the component types may live in the server/client
    /// assemblies rather than shared.
    /// </remarks>
    [DataField]
    public HashSet<CompName> RequireComponents = [];

    protected override IEnumerable<EntProtoId> GetSpawnsImplementation(
        IRobustRandom rand,
        IEntityManager entMan,
        IPrototypeManager proto,
        EntityTableContext ctx)
    {
        var candidates = entMan.System<RandomEntitySelectorSystem>()
            .GetCandidates(
                EntityType,
                ExcludeComponents,
                RequireComponents);
        if (candidates.Count == 0)
            yield break;

        yield return rand.Pick(candidates);
    }

    protected override IEnumerable<(EntProtoId spawn, double)> ListSpawnsImplementation(
        IEntityManager entMan,
        IPrototypeManager proto,
        EntityTableContext ctx)
    {
        var candidates = entMan.System<RandomEntitySelectorSystem>()
            .GetCandidates(
                EntityType,
                ExcludeComponents,
                RequireComponents);
        if (candidates.Count == 0)
            yield break;

        var probability = 1.0 / candidates.Count;
        foreach (var candidate in candidates)
        {
            yield return (candidate, probability);
        }
    }

    protected override IEnumerable<(EntProtoId spawn, double)> AverageSpawnsImplementation(
        IEntityManager entMan,
        IPrototypeManager proto,
        EntityTableContext ctx)
    {
        return ListSpawnsImplementation(entMan, proto, ctx);
    }
}
