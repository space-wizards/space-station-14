using System.Threading;
using System.Threading.Tasks;
using Content.Server.NPC.Pathfinding;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC.Systems;
using Content.Shared.Strip;
using Content.Shared.Strip.Components;
using Robust.Shared.Containers;
using Robust.Shared.Random;

namespace Content.Server.NPC.HTN.PrimitiveTasks.Operators.Specific;

/// <summary>
/// Picks a nearby alive, non-friendly mob that has an item in an
/// inventory slot or a hand and stores the target, slot/hand, and a path to it.
/// </summary>
public sealed partial class PickStripTargetOperator : HTNOperator
{
    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private PathfindingSystem _pathfinding = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private NpcFactionSystem _npcFaction = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedStrippableSystem _strippable = default!;
    [Dependency] private IRobustRandom _random = default!;

    /// <summary>
    /// Range (key) to search for nearby mobs.
    /// </summary>
    [DataField]
    public string RangeKey = NPCBlackboard.VisionRadius;

    /// <summary>
    /// Blackboard key for the mob to strip.
    /// </summary>
    [DataField]
    public string TargetKey = NPCBlackboard.StripTarget;

    /// <summary>
    /// Blackboard key for the inventory slot or hand name to strip from.
    /// </summary>
    [DataField]
    public string SlotKey = NPCBlackboard.StripSlot;

    /// <summary>
    /// Blackboard key for whether the strip target is a hand rather than an inventory slot.
    /// </summary>
    [DataField]
    public string HandKey = NPCBlackboard.StripIsHand;

    /// <summary>
    /// Blackboard key for the entity coordinates to move to.
    /// </summary>
    [DataField]
    public string TargetMoveKey = NPCBlackboard.TargetCoordinates;

    public override async Task<(bool Valid, Dictionary<string, object>? Effects)> Plan(NPCBlackboard blackboard,
        CancellationToken cancelToken)
    {
        var owner = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);

        if (!blackboard.TryGetValue<float>(RangeKey, out var range, _entManager))
            return (false, null);

        foreach (var target in _lookup.GetEntitiesInRange(owner, range, LookupFlags.Uncontained & ~LookupFlags.Sensors))
        {
            if (target == owner)
                continue;

            if (!_mobState.IsAlive(target))
                continue;

            if (!_entManager.HasComponent<StrippableComponent>(target))
                continue;

            if (_npcFaction.IsEntityFriendly(owner, target))
                continue;

            if (!TryFindStealable(owner, target, out var slot, out var isHand))
                continue;

            var path = await _pathfinding.GetPath(owner, target, SharedInteractionSystem.InteractionRange, cancelToken);

            if (cancelToken.IsCancellationRequested
                || _entManager.Deleted(owner)
                || _entManager.IsQueuedForDeletion(owner))
            {
                return (false, null);
            }

            if (path.Result == PathResult.NoPath)
                continue;

            if (_entManager.Deleted(target)
                || _entManager.IsQueuedForDeletion(target)
                || !_entManager.TryGetComponent<TransformComponent>(target, out var targetXform))
            {
                continue;
            }

            return (true, new Dictionary<string, object>()
            {
                { TargetKey, target },
                { SlotKey, slot },
                { HandKey, isHand },
                { TargetMoveKey, targetXform.Coordinates },
                { NPCBlackboard.PathfindKey, path },
            });
        }

        return (false, null);
    }

    /// <summary>
    /// Checks whether the target has something in a hand or inventory slot that can be stripped.
    /// Reachability is intentionally not checked here since the NPC may still be moving
    /// towards the target. <see cref="StripItemOperator"/> validates range when it starts the strip.
    /// </summary>
    private bool TryFindStealable(EntityUid user, EntityUid target, out string slot, out bool isHand)
    {
        slot = string.Empty;
        isHand = false;

        if (!_entManager.HasComponent<HandsComponent>(user))
            return false;

        if (_entManager.TryGetComponent<HandsComponent>(target, out var hands))
        {
            foreach (var (handName, _) in hands.Hands)
            {
                if (!_hands.TryGetHeldItem(target, handName, out var held, hideVirtualItems: true))
                    continue;

                if (!_strippable.CanStripRemoveHand(user, (target, hands), held.Value, handName, popup: false))
                    continue;

                slot = handName;
                isHand = true;
                return true;
            }
        }

        var inventoryEntities = new List<EntityUid>(_inventory.GetHandOrInventoryEntities(target));
        _random.Shuffle(inventoryEntities);
        foreach (var inventoryEntity in inventoryEntities)
        {
            if (!_inventory.TryGetContainingSlot(inventoryEntity, out var slotDefinition)
                || !_inventory.TryGetSlotContainer(target, slotDefinition.Name, out var containerSlot, out _))
                continue;

            if (containerSlot.ContainedEntity is not { Valid: true } item)
                continue;

            if (_entManager.HasComponent<VirtualItemComponent>(item))
                continue;

            if (!_container.CanRemove(item, containerSlot))
                continue;

            if (!_strippable.CanStripRemoveInventory(user, target, item, containerSlot.ID, popup: false))
                continue;

            slot = containerSlot.ID;
            return true;
        }

        return false;
    }
}
