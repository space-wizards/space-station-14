using System.Numerics;
using Content.Shared.Decals;
using Content.Shared.Maps;
using Content.Shared.Procedural;
using Content.Shared.Whitelist;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Utility;
using Robust.Shared.Random;

namespace Content.Server.Procedural;

public sealed partial class DungeonSystem
{
    // Temporary caches.
    private readonly HashSet<EntityUid> _entitySet = new();
    private readonly List<DungeonRoomPrototype> _availableRooms = new();

    /// <summary>
    /// Gets a random dungeon room matching the specified area, whitelist and size.
    /// </summary>
    public DungeonRoomPrototype? GetRoomPrototype(Vector2i size, IRobustRandom random, EntityWhitelist? whitelist = null)
    {
        return GetRoomPrototype(random, whitelist, minSize: size, maxSize: size);
    }

    /// <summary>
    /// Gets a random dungeon room matching the specified area and whitelist and size range
    /// </summary>
    public DungeonRoomPrototype? GetRoomPrototype(IRobustRandom random,
        EntityWhitelist? whitelist = null,
        Vector2i? minSize = null,
        Vector2i? maxSize = null)
    {
        // Can never be true.
        if (whitelist is { Tags: null })
        {
            return null;
        }

        _availableRooms.Clear();

        foreach (var proto in ProtoMan.EnumeratePrototypes<DungeonRoomPrototype>())
        {
            if (minSize is not null && (proto.Size.X < minSize.Value.X || proto.Size.Y < minSize.Value.Y))
                continue;

            if (maxSize is not null && (proto.Size.X > maxSize.Value.X || proto.Size.Y > maxSize.Value.Y))
                continue;

            if (whitelist == null)
            {
                _availableRooms.Add(proto);
                continue;
            }

            foreach (var tag in whitelist.Tags)
            {
                if (!proto.Tags.Contains(tag))
                    continue;

                _availableRooms.Add(proto);
                break;
            }
        }

        if (_availableRooms.Count == 0)
            return null;

        var room = _availableRooms[random.Next(_availableRooms.Count)];

        return room;
    }

    public void SpawnRoom(
        EntityUid gridUid,
        MapGridComponent grid,
        Vector2i origin,
        DungeonRoomPrototype room,
        IRobustRandom random,
        HashSet<Vector2i>? reservedTiles,
        bool clearExisting = false,
        bool rotation = false)
    {
        var originTransform = Matrix3Helpers.CreateTranslation(origin.X, origin.Y);
        var roomRotation = Angle.Zero;

        if (rotation)
        {
            roomRotation = GetRoomRotation(room, random);
        }

        var roomTransform = Matrix3Helpers.CreateTransform((Vector2)room.Size / 2f, roomRotation);
        var finalTransform = Matrix3x2.Multiply(roomTransform, originTransform);

        SpawnRoom(gridUid, grid, finalTransform, room, reservedTiles, clearExisting);
    }

    public static bool IsInRoom(DungeonRoomPrototype room, Vector2 position)
    {
        return position.X >= room.Offset.X &&
               position.Y >= room.Offset.Y &&
               position.X < room.Offset.X + room.Size.X &&
               position.Y < room.Offset.Y + room.Size.Y;
    }

    public Angle GetRoomRotation(DungeonRoomPrototype room, IRobustRandom random)
    {
        var roomRotation = Angle.Zero;

        if (room.Size.X == room.Size.Y)
        {
            // Give it a random rotation
            roomRotation = random.Next(4) * Math.PI / 2;
        }
        else if (random.Next(2) == 1)
        {
            roomRotation += Math.PI;
        }

        return roomRotation;
    }

    public void SpawnRoom(
        EntityUid gridUid,
        MapGridComponent grid,
        Matrix3x2 roomTransform,
        DungeonRoomPrototype room,
        HashSet<Vector2i>? reservedTiles = null,
        bool clearExisting = false)
    {
        var atlas = GetAtlas(room);
        var atlasRoom = atlas.GetRoom(room);
        var roomDimensions = room.Size;

        var finalRoomRotation = roomTransform.Rotation();

        var roomCenter = (room.Offset + room.Size / 2f) * grid.TileSize;
        var tileOffset = -roomCenter + grid.TileSizeHalfVector;
        _tiles.Clear();

        // Load tiles
        for (var x = 0; x < roomDimensions.X; x++)
        {
            for (var y = 0; y < roomDimensions.Y; y++)
            {
                var indices = new Vector2i(x + room.Offset.X, y + room.Offset.Y);
                var tile = atlas.Tiles.GetValueOrDefault(indices);

                var tilePos = Vector2.Transform(indices + tileOffset, roomTransform);
                var rounded = tilePos.Floored();

                if (!clearExisting && reservedTiles?.Contains(rounded) == true)
                    continue;

                if (room.IgnoreTile is not null)
                {
                    if (room.IgnoreTile == _tileDefManager[tile.TypeId].ID)
                        continue;
                }

                _tiles.Add((rounded, tile));

                if (clearExisting)
                {
                    var anchored = _maps.GetAnchoredEntities((gridUid, grid), rounded);
                    foreach (var ent in anchored)
                    {
                        QueueDel(ent);
                    }
                }
            }
        }

        _maps.SetTiles(gridUid, grid, _tiles);

        // Load entities
        foreach (var templateEnt in atlasRoom.Entities)
        {
            var childPos = Vector2.Transform(templateEnt.LocalPosition - roomCenter, roomTransform);

            if (!clearExisting && reservedTiles?.Contains(childPos.Floored()) == true)
                continue;

            var childRot = templateEnt.LocalRotation + finalRoomRotation;

            // TODO: Copy the templated entity's component data too, we only have the prototype.
            var ent = Spawn(templateEnt.Prototype, new EntityCoordinates(gridUid, childPos));

            var childXform = _xformQuery.GetComponent(ent);
            var anchored = templateEnt.Anchored;
            _transform.SetLocalRotation(ent, childRot, childXform);

            // If the templated entity was anchored then anchor us too.
            if (anchored && !childXform.Anchored)
                _transform.AnchorEntity((ent, childXform), (gridUid, grid));
            else if (!anchored && childXform.Anchored)
                _transform.Unanchor(ent, childXform);
        }

        // Load decals
        foreach (var decal in atlasRoom.Decals)
        {
            // Offset by 0.5 because decals are offset from bot-left corner
            // So we convert it to center of tile then convert it back again after transform.
            // Do these shenanigans because 32x32 decals assume as they are centered on bottom-left of tiles.
            var position = Vector2.Transform(decal.Coordinates + grid.TileSizeHalfVector - roomCenter, roomTransform);
            position -= grid.TileSizeHalfVector;

            if (!clearExisting && reservedTiles?.Contains(position.Floored()) == true)
                continue;

            // Umm uhh I love decals so uhhhh idk what to do about this
            var angle = (decal.Angle + finalRoomRotation).Reduced();

            // Adjust because 32x32 so we can't rotate cleanly
            // Yeah idk about the uhh vectors here but it looked visually okay but they may still be off by 1.
            // Also EyeManager.PixelsPerMeter should really be in shared.
            if (angle.Equals(Math.PI))
            {
                position += new Vector2(-1f / 32f, 1f / 32f);
            }
            else if (angle.Equals(-Math.PI / 2f))
            {
                position += new Vector2(-1f / 32f, 0f);
            }
            else if (angle.Equals(Math.PI / 2f))
            {
                position += new Vector2(0f, 1f / 32f);
            }
            else if (angle.Equals(Math.PI * 1.5f))
            {
                // I hate this but decals are bottom-left rather than center position and doing the
                // matrix ops is a PITA hence this workaround for now; I also don't want to add a stupid
                // field for 1 specific op on decals
                if (decal.Id != "DiagonalCheckerAOverlay" &&
                    decal.Id != "DiagonalCheckerBOverlay")
                {
                    position += new Vector2(-1f / 32f, 0f);
                }
            }

            var tilePos = position.Floored();

            // Fallback because uhhhhhhhh yeah, a corner tile might look valid on the original
            // but place 1 nanometre off grid and fail the add.
            if (!_maps.TryGetTileRef(gridUid, grid, tilePos, out var tileRef) || tileRef.Tile.IsEmpty)
            {
                _maps.SetTile(gridUid, grid, tilePos, _tile.GetVariantTile((ContentTileDefinition)_tileDefManager[FallbackTileId], _random));
            }

            var result = _decals.TryAddDecal(
                decal.Id,
                new EntityCoordinates(gridUid, position),
                out _,
                decal.Color,
                angle,
                decal.ZIndex,
                decal.Cleanable);

            DebugTools.Assert(result);
        }
    }
}
