using System.Numerics;
using System.Threading.Tasks;
using Content.Server.Ghost.Roles.Components;
using Content.Shared.Doors.Components;
using Content.Shared.NodeContainer;
using Content.Shared.Wall;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;

namespace Content.Server.Procedural.DungeonJob;

public sealed partial class DungeonJob
{
    /*
     * Layers queue everything they spawn here instead of spawning it straight away, and every lookup layers do
     * (tile free, walls, anchored entities...) checks the queue before falling back to the real grid.
     * That way later layers can swap or skip queued entities for free (e.g. ores replacing fill rock) and
     * the whole lot gets spawned at the end in one go.
     * This saves SIGNIFICANT allocations and runtime speed for large dungeon configs.
     */

    /// <summary>
    /// Entities waiting to be spawned on each tile, in the order they were queued.
    /// </summary>
    private readonly Dictionary<Vector2i, List<PendingSpawn>> _pendingSpawns = new();

    /// <summary>
    /// Cached prototype data for checking queued entities the same way we'd check spawned ones.
    /// </summary>
    private readonly Dictionary<EntProtoId, PendingInfo> _pendingInfo = new();

    /// <summary>
    /// Room markers stamp a whole room onto the grid when they spawn, so they can't wait until the end.
    /// </summary>
    private bool _roomFillQueued;

    /// <param name="StripGhostRoles">Whether to remove any ghost roles once it's spawned.</param>
    /// <param name="Position">Grid-local position if not the tile centre, e.g. room furniture.</param>
    /// <param name="Anchored">Overrides whether the prototype is anchored.</param>
    private record struct PendingSpawn(
        EntProtoId Prototype,
        bool StripGhostRoles = false,
        Vector2? Position = null,
        Angle Rotation = default,
        bool? Anchored = null);

    private readonly record struct PendingInfo(
        bool Anchored,
        bool Hard,
        int CollisionLayer,
        int CollisionMask,
        bool Wall,
        bool Door,
        bool PowerNode,
        bool RoomFill);

    private void QueueSpawn(Vector2i tile, PendingSpawn spawn)
    {
        if (!_pendingSpawns.TryGetValue(tile, out var list))
        {
            list = new List<PendingSpawn>(1);
            _pendingSpawns[tile] = list;
        }

        list.Add(spawn);
        _roomFillQueued |= GetPendingInfo(spawn.Prototype).RoomFill;
    }

    /// <summary>
    /// Queues an entity on the tile's centre.
    /// </summary>
    private void QueueSpawn(Vector2i tile, EntProtoId proto, bool stripGhostRoles = false)
    {
        QueueSpawn(tile, new PendingSpawn(proto, stripGhostRoles));
    }

    private void QueueRoomSpawn(DungeonRoomSpawn spawn)
    {
        QueueSpawn(spawn.Position.Floored(), new PendingSpawn(
            spawn.Prototype,
            Position: spawn.Position,
            Rotation: spawn.Rotation,
            Anchored: spawn.Anchored));
    }

    private void QueueSpawns(Vector2i tile, IEnumerable<EntProtoId> protos, bool stripGhostRoles = false)
    {
        foreach (var proto in protos)
        {
            QueueSpawn(tile, proto, stripGhostRoles);
        }
    }

    /// <summary>
    /// Swaps the first queued <paramref name="from"/> on the tile for <paramref name="to"/>.
    /// </summary>
    private bool TryReplaceQueued(Vector2i tile, EntProtoId from, EntProtoId to)
    {
        if (!_pendingSpawns.TryGetValue(tile, out var list))
            return false;

        for (var i = 0; i < list.Count; i++)
        {
            if (list[i].Prototype != from)
                continue;

            list[i] = list[i] with { Prototype = to };
            return true;
        }

        return false;
    }

    private bool IsQueued(Vector2i tile, EntProtoId proto)
    {
        if (!_pendingSpawns.TryGetValue(tile, out var list))
            return false;

        foreach (var pending in list)
        {
            if (pending.Prototype == proto)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Spawns everything queued.
    /// </summary>
    private async Task FlushSpawns()
    {
        if (_pendingSpawns.Count == 0)
            return;

        foreach (var (tile, list) in _pendingSpawns)
        {
            var centre = _maps.GridTileToLocal(_gridUid, _grid, tile);

            foreach (var pending in list)
            {
                var coords = pending.Position is { } position ? new EntityCoordinates(_gridUid, position) : centre;
                var uid = _entManager.SpawnAttachedTo(pending.Prototype, coords);

                if (pending.Rotation != Angle.Zero || pending.Anchored != null)
                    ApplyPlacement(uid, pending);

                if (pending.StripGhostRoles)
                {
                    _entManager.RemoveComponent<GhostRoleComponent>(uid);
                    _entManager.RemoveComponent<GhostTakeoverAvailableComponent>(uid);
                }
            }

            await SuspendDungeon();

            if (!ValidateResume())
                break;
        }

        _pendingSpawns.Clear();
        _roomFillQueued = false;
    }

    private void ApplyPlacement(EntityUid uid, PendingSpawn pending)
    {
        var xform = _xformQuery.GetComponent(uid);

        if (pending.Rotation != Angle.Zero)
            _transform.SetLocalRotation(uid, pending.Rotation, xform);

        if (pending.Anchored == true && !xform.Anchored)
            _transform.AnchorEntity((uid, xform), (_gridUid, _grid));
        else if (pending.Anchored == false && xform.Anchored)
            _transform.Unanchor(uid, xform);
    }

    private bool IsAnchored(PendingSpawn pending, PendingInfo info)
    {
        return pending.Anchored ?? info.Anchored;
    }

    private PendingInfo GetPendingInfo(EntProtoId id)
    {
        if (_pendingInfo.TryGetValue(id, out var info))
            return info;

        var factory = _entManager.ComponentFactory;
        var proto = _prototype.Index(id);
        var hard = false;
        var layer = 0;
        var mask = 0;

        var canCollide = !proto.TryComp(out PhysicsComponent? physics, factory) || physics.CanCollide;

        if (canCollide && proto.TryComp(out FixturesComponent? fixtures, factory))
        {
            foreach (var fixture in fixtures.Fixtures.Values)
            {
                hard |= fixture.Hard;
                layer |= fixture.CollisionLayer;
                mask |= fixture.CollisionMask;
            }
        }

        info = new PendingInfo(
            proto.TryComp<TransformComponent>(out var xform, factory) && xform.Anchored,
            hard,
            layer,
            mask,
            proto.HasComp<WallComponent>(factory),
            proto.HasComp<DoorComponent>(factory),
            proto.TryComp<NodeContainerComponent>(out var nodes, factory) && nodes.Nodes.ContainsKey("power"),
            proto.HasComp<RoomFillComponent>(factory));

        _pendingInfo[id] = info;
        return info;
    }

    /// <summary>
    /// Whether no anchored hard entity on the tile, queued or spawned, matches the collision layer or mask.
    /// </summary>
    private bool IsTileFree(Vector2i tile, int collisionLayer = DungeonSystem.CollisionLayer, int collisionMask = DungeonSystem.CollisionMask)
    {
        if (_pendingSpawns.TryGetValue(tile, out var list))
        {
            foreach (var pending in list)
            {
                var info = GetPendingInfo(pending.Prototype);

                if (!IsAnchored(pending, info) || !info.Hard)
                    continue;

                if ((info.CollisionMask & collisionLayer) != 0x0 ||
                    (info.CollisionLayer & collisionMask) != 0x0)
                {
                    return false;
                }
            }
        }

        return _anchorable.TileFree((_gridUid, _grid), tile, collisionLayer, collisionMask);
    }

    private bool HasWall(Vector2i tile)
    {
        return AnyAnchored(tile, static info => info.Wall, static (job, uid) => job._entManager.HasComponent<WallComponent>(uid));
    }

    /// <summary>
    /// Anything anchored, hard and collidable on the tile, optionally ignoring doors.
    /// </summary>
    private bool HasHardAnchored(Vector2i tile, bool ignoreDoors = false)
    {
        if (ignoreDoors)
        {
            return AnyAnchored(tile,
                static info => info.Hard && !info.Door,
                static (job, uid) => job.IsHard(uid) && !job._entManager.HasComponent<DoorComponent>(uid));
        }

        return AnyAnchored(tile, static info => info.Hard, static (job, uid) => job.IsHard(uid));
    }

    private bool HasPowerNode(Vector2i tile)
    {
        return AnyAnchored(tile,
            static info => info.PowerNode,
            static (job, uid) => job._entManager.TryGetComponent(uid, out NodeContainerComponent? nodes) && nodes.Nodes.ContainsKey("power"));
    }

    private bool IsHard(EntityUid uid)
    {
        return _physicsQuery.TryGetComponent(uid, out var physics) && physics.CanCollide && physics.Hard;
    }

    /// <summary>
    /// Checks queued anchored entities on the tile, then spawned ones.
    /// </summary>
    private bool AnyAnchored(Vector2i tile, Func<PendingInfo, bool> queued, Func<DungeonJob, EntityUid, bool> spawned)
    {
        if (_pendingSpawns.TryGetValue(tile, out var list))
        {
            foreach (var pending in list)
            {
                var info = GetPendingInfo(pending.Prototype);

                if (IsAnchored(pending, info) && queued(info))
                    return true;
            }
        }

        var anchored = _maps.GetAnchoredEntities(_gridUid, _grid, tile);

        while (anchored.MoveNext(out var uid))
        {
            if (spawned(this, uid.Value))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Drops queued entities on the tile that would block movement, used to clear doorways.
    /// </summary>
    private void RemoveQueuedBlockers(Vector2i tile)
    {
        if (!_pendingSpawns.TryGetValue(tile, out var list))
            return;

        list.RemoveAll(pending =>
        {
            var info = GetPendingInfo(pending.Prototype);
            return info.Hard &&
                   ((DungeonSystem.CollisionMask & info.CollisionLayer) != 0x0 ||
                    (DungeonSystem.CollisionLayer & info.CollisionMask) != 0x0);
        });
    }
}
