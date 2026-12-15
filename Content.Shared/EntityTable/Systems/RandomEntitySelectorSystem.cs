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

    private readonly ProtoId<TagPrototype> _petTag = "VimPilot";
    private readonly ProtoId<NpcFactionPrototype> _enemyOfHostiles = "NanoTrasen";

    private const string HtnComponentName = "HTN";

    public override void Initialize()
    {
        base.Initialize();

        BuildIndex();
    }

    /// <summary>
    /// Gets the candidate prototypes for the given type, optionally excluding any prototype
    /// that has one of the components named in <paramref name="excludeComponents"/>.
    /// </summary>
    /// <param name="type">The category to select candidates from.</param>
    /// <param name="excludeComponents">
    /// Component prototype names contained in candidates to exclude. Null or empty disables exclusion.
    /// </param>
    public IReadOnlyList<EntProtoId> GetCandidates(RandomEntitySelectorType type,
        List<string>? excludeComponents = null)
    {
        var candidates = _candidates[type];

        if (excludeComponents is null || excludeComponents.Count == 0)
            return candidates;

        var filtered = new List<EntProtoId>(candidates.Count);
        foreach (var candidate in candidates)
        {
            var prototype = ProtoMan.Index(candidate);
            var excluded = false;
            foreach (var exclude in excludeComponents)
            {
                if (prototype.Components.ContainsKey(exclude))
                {
                    excluded = true;
                    break;
                }
            }

            if (!excluded)
                filtered.Add(candidate);
        }

        return filtered;
    }

    [SubscribeLocalEvent]
    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<EntityPrototype>())
            BuildIndex();
    }

    private void BuildIndex()
    {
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

            if (prototype.TryComp<MobStateComponent>(out _, Factory)
                && prototype.Components.ContainsKey(HtnComponentName)) // Skip catatonic mobs.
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
