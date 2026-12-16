using System.Linq;
using Content.Shared.EntityTable.EntitySelectors;
using Content.Shared.Item;
using Content.Shared.Mobs.Components;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Prototypes;
using Content.Shared.Tag;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared.EntityTable.Systems;

public sealed partial class RandomEntitySelectorSystem : EntitySystem
{
    private readonly Dictionary<RandomEntitySelectorType, List<EntProtoId>> _candidates = new()
    {
        { RandomEntitySelectorType.Any, [] },
        { RandomEntitySelectorType.Item, [] },
        { RandomEntitySelectorType.Mob, [] },
        { RandomEntitySelectorType.AngryMob, [] },
        { RandomEntitySelectorType.Pet, [] },
    };


    /// <summary>
    /// Filtered cache for custom component exclusion and requirements in addition to the more general
    /// <see cref="RandomEntitySelectorType"/>.
    /// </summary>
    private readonly Dictionary<(RandomEntitySelectorType Type, string Excluded, string Required), List<EntProtoId>>
        _filteredCache = new();

    private readonly ProtoId<TagPrototype> _petTag = "VimPilot";
    private readonly ProtoId<NpcFactionPrototype> _enemyOfHostiles = "NanoTrasen";

    public override void Initialize()
    {
        base.Initialize();

        BuildIndex();
    }

    /// <summary>
    /// Gets the candidate prototypes for the given type.
    /// </summary>
    /// <param name="type">The category to select candidates from.</param>
    /// <param name="excludeComponents">
    /// Component prototype names contained in candidates to exclude. Null or empty disables exclusion.
    /// </param>
    /// <param name="requireComponents">
    /// Component prototype names that candidates must contain to be included. Null or empty disables the requirement.
    /// </param>
    public IReadOnlyList<EntProtoId> GetCandidates(RandomEntitySelectorType type,
        List<string>? excludeComponents = null,
        List<string>? requireComponents = null)
    {
        if (excludeComponents is not { Count: > 0 } && requireComponents is not { Count: > 0 })
            return _candidates[type];

        var excludedKey = excludeComponents is null ? "" : string.Join(",", excludeComponents);
        var requiredKey = requireComponents is null ? "" : string.Join(",", requireComponents);
        var key = (type, excludedKey, requiredKey);

        if (_filteredCache.TryGetValue(key, out var cached))
            return cached;

        var candidates = _candidates[type];
        var filtered = new List<EntProtoId>(candidates.Count);
        foreach (var candidate in candidates)
        {
            var prototype = ProtoMan.Index(candidate);
            if (!MatchesFilters(prototype, excludeComponents, requireComponents))
                continue;

            filtered.Add(candidate);
        }

        _filteredCache[key] = filtered;
        return filtered;
    }

    private static bool MatchesFilters(EntityPrototype prototype,
        List<string>? excludeComponents,
        List<string>? requireComponents)
    {
        if (excludeComponents is { Count: > 0 })
        {
            foreach (var exclude in excludeComponents)
            {
                if (prototype.Components.ContainsKey(exclude))
                    return false;
            }
        }

        if (requireComponents is { Count: > 0 })
        {
            foreach (var require in requireComponents)
            {
                if (!prototype.Components.ContainsKey(require))
                    return false;
            }
        }

        return true;
    }

    [SubscribeLocalEvent]
    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<EntityPrototype>())
            BuildIndex();
    }

    private void BuildIndex()
    {
        _filteredCache.Clear();

        foreach (var candidates in _candidates.Values)
        {
            candidates.Clear();
        }

        var mapGridCompName = Factory.GetComponentName<MapGridComponent>();
        var physicsCompName = Factory.GetComponentName<PhysicsComponent>();
        var tagSystem = EntityManager.System<TagSystem>();

        foreach (var prototype in ProtoMan.EnumeratePrototypes<EntityPrototype>())
        {
            if (prototype.Abstract ||
                prototype.HideSpawnMenu ||
                prototype.Components.ContainsKey(mapGridCompName) ||
                !prototype.Components.ContainsKey(physicsCompName))
            {
                continue;
            }

            _candidates[RandomEntitySelectorType.Any].Add(prototype.ID);

            if (prototype.TryComp<ItemComponent>(out _, Factory))
                _candidates[RandomEntitySelectorType.Item].Add(prototype.ID);

            if (prototype.TryComp<MobStateComponent>(out _, Factory))
            {
                _candidates[RandomEntitySelectorType.Mob].Add(prototype.ID);

                if (prototype.TryComp<NpcFactionMemberComponent>(out var factionMember, Factory)
                    && factionMember.Factions.Any(faction
                        => ProtoMan.Index(faction).Hostile.Contains(_enemyOfHostiles)))
                {
                    _candidates[RandomEntitySelectorType.AngryMob].Add(prototype.ID);
                }

                if (prototype.TryComp<TagComponent>(out var tag, Factory)
                    && tagSystem.HasAllTags(tag, _petTag))
                {
                    _candidates[RandomEntitySelectorType.Pet].Add(prototype.ID);
                }
            }
        }
    }
}
