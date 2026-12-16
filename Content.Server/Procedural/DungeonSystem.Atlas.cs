using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Content.Shared.Decals;
using Content.Shared.Procedural;
using Robust.Shared.Map;
using Robust.Shared.Map.Events;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Markdown;
using Robust.Shared.Serialization.Markdown.Mapping;
using Robust.Shared.Serialization.Markdown.Sequence;
using Robust.Shared.Serialization.Markdown.Value;
using Robust.Shared.Utility;

namespace Content.Server.Procedural;

/// <summary>
/// Slim copy of a dungeon atlas map file.
/// </summary>
public sealed class DungeonAtlas
{
    public readonly ResPath Path;

    public readonly Dictionary<Vector2i, Tile> Tiles = new();

    /// <summary>
    /// Entities parented directly to the atlas grid.
    /// </summary>
    public readonly List<DungeonAtlasEntity> Entities = new();

    /// <summary>
    /// Decals in grid-local coordinates.
    /// </summary>
    public readonly List<Decal> Decals = new();

    private readonly Dictionary<string, DungeonAtlasRoom> _rooms = new();

    public DungeonAtlas(ResPath path)
    {
        Path = path;
    }

    /// <summary>
    /// Gets the entities and decals inside a room's bounds, bucketed once per room.
    /// </summary>
    public DungeonAtlasRoom GetRoom(DungeonRoomPrototype room)
    {
        if (_rooms.TryGetValue(room.ID, out var data))
            return data;

        data = new DungeonAtlasRoom();

        foreach (var ent in Entities)
        {
            if (DungeonSystem.IsInRoom(room, ent.LocalPosition))
                data.Entities.Add(ent);
        }

        foreach (var decal in Decals)
        {
            if (DungeonSystem.IsInRoom(room, decal.Coordinates))
                data.Decals.Add(decal);
        }

        _rooms[room.ID] = data;
        return data;
    }
}

public sealed class DungeonAtlasRoom
{
    public readonly List<DungeonAtlasEntity> Entities = new();
    public readonly List<Decal> Decals = new();
}

public readonly record struct DungeonAtlasEntity(EntProtoId Prototype, Vector2 LocalPosition, Angle LocalRotation, bool Anchored);

public sealed partial class DungeonSystem
{
    /// <summary>
    /// Atlases being read or already read.
    /// </summary>
    private readonly Dictionary<ResPath, Task<DungeonAtlas>> _atlases = new();

    private AtlasReadContext? _atlasContext;

    /// <summary>
    /// Gets the parsed atlas for a room, waiting on it if it's still being read.
    /// Prefer <see cref="GetAtlasAsync(ResPath)"/> where the caller can wait without blocking.
    /// </summary>
    public DungeonAtlas GetAtlas(DungeonRoomPrototype room)
    {
        return GetAtlas(room.AtlasPath);
    }

    /// <inheritdoc cref="GetAtlas(DungeonRoomPrototype)"/>
    public DungeonAtlas GetAtlas(ResPath path)
    {
        return GetAtlasAsync(path).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Gets the parsed atlas, starting a read on the thread pool the first time it's asked for.
    /// Jobs should wait on it with <see cref="Robust.Shared.CPUJob.JobQueues.Job{T}"/>'s WaitAsyncTask.
    /// </summary>
    public Task<DungeonAtlas> GetAtlasAsync(ResPath path)
    {
        // Retry ones that failed, e.g. after the file was fixed.
        if (_atlases.TryGetValue(path, out var task) && !task.IsFaulted && !task.IsCanceled)
            return task;

        var context = _atlasContext ??= GetAtlasReadContext();
        task = Task.Run(() => ReadAtlas(path, context));
        _atlases[path] = task;

        // Preloads don't wait on these so say something rather than when actually used.
        task.ContinueWith(failed => Log.Error($"Failed to read dungeon atlas {path}: {failed.Exception}"),
            TaskContinuationOptions.OnlyOnFaulted);

        return task;
    }

    /// <summary>
    /// Drops a cached atlas so it gets re-read from disk next time.
    /// </summary>
    public bool InvalidateAtlas(ResPath path)
    {
        return _atlases.Remove(path);
    }

    private sealed record AtlasReadContext(BeforeEntityReadEvent Migrations, Dictionary<string, string> TileAliases);

    private AtlasReadContext GetAtlasReadContext()
    {
        // Same prototype migrations the map loader applies.
        var migrations = new BeforeEntityReadEvent();
        RaiseLocalEvent(migrations);

        var tileAliases = new Dictionary<string, string>(ProtoMan.Count<TileAliasPrototype>());
        foreach (var alias in ProtoMan.EnumeratePrototypes<TileAliasPrototype>())
        {
            tileAliases[alias.ID] = alias.Target;
        }

        return new AtlasReadContext(migrations, tileAliases);
    }

    private DungeonAtlas ReadAtlas(ResPath path, AtlasReadContext context)
    {
        MappingDataNode data;

        using (var reader = _resources.ContentFileReadText(path.ToRootedPath()))
        {
            var documents = DataNodeParser.ParseYamlStream(reader).ToArray();

            if (documents.Length != 1 || documents[0].Root is not MappingDataNode root)
                throw new Exception($"Dungeon atlas {path} should be a single yaml mapping");

            data = root;
        }

        var atlas = new DungeonAtlas(path);

        int? gridYamlId = null;
        var candidates = new List<(int Parent, DungeonAtlasEntity Entity)>();
        var migrations = context.Migrations;
        var tileAliases = context.TileAliases;

        // Yaml tile id -> runtime tile id.
        var tileMap = new Dictionary<int, int>();

        foreach (var (key, value) in data.Get<MappingDataNode>("tilemap"))
        {
            var tileName = ((ValueDataNode) value).Value;
            tileName = tileAliases.GetValueOrDefault(tileName, tileName);
            tileMap[int.Parse(key, CultureInfo.InvariantCulture)] = _tileDefManager[tileName].TileId;
        }

        foreach (var groupNode in data.Get<SequenceDataNode>("entities"))
        {
            var group = (MappingDataNode) groupNode;
            var protoId = group.Get<ValueDataNode>("proto").Value;
            EntityPrototype? proto = null;

            // Deleted prototypes get removed after a map load along with anything parented to them.
            if (migrations.DeletedPrototypes.Contains(protoId))
                protoId = string.Empty;
            else
                protoId = migrations.RenamedPrototypes.GetValueOrDefault(protoId, protoId);

            if (protoId != string.Empty && !ProtoMan.TryIndex<EntityPrototype>(protoId, out proto))
            {
                Log.Error($"Unknown prototype {protoId} in dungeon atlas {path}");
                continue;
            }

            // Whether the prototype is anchored by default, the file only stores the field when it differs.
            var protoAnchored = proto != null &&
                                proto.TryComp(out TransformComponent? protoXform, Factory) &&
                                protoXform.Anchored;

            foreach (var entNode in group.Get<SequenceDataNode>("entities"))
            {
                var ent = (MappingDataNode) entNode;
                var yamlId = ent.Get<ValueDataNode>("uid").AsInt();

                if (!ent.TryGet("components", out SequenceDataNode? components))
                    continue;

                MappingDataNode? xform = null;

                foreach (var compNode in components)
                {
                    var comp = (MappingDataNode) compNode;

                    switch (comp.Get<ValueDataNode>("type").Value)
                    {
                        case "Transform":
                            xform = comp;
                            break;
                        case "MapGrid":
                            if (gridYamlId != null)
                                throw new Exception($"Dungeon atlas {path} must contain exactly one grid");

                            gridYamlId = yamlId;
                            ReadTiles(atlas, comp, tileMap);
                            break;
                        case "DecalChunk":
                            ReadDecals(atlas, comp);
                            break;
                        case "DecalGrid":
                            ReadLegacyDecals(atlas, comp);
                            break;
                    }
                }

                // Ignore anything not parented directly to the grid.
                if (proto == null ||
                    xform == null ||
                    !xform.TryGet("parent", out ValueDataNode? parent))
                {
                    continue;
                }

                var pos = xform.TryGet("pos", out var posNode)
                    ? _serManager.Read<Vector2>(posNode)
                    : Vector2.Zero;

                var rot = xform.TryGet("rot", out var rotNode)
                    ? _serManager.Read<Angle>(rotNode)
                    : Angle.Zero;

                var anchored = xform.TryGet("anchored", out var anchoredNode)
                    ? _serManager.Read<bool>(anchoredNode)
                    : protoAnchored;

                // Anchoring snaps to the tile centre when the map is loaded.
                if (anchored)
                    pos = pos.Floored() + new Vector2(0.5f, 0.5f);

                candidates.Add((parent.AsInt(), new DungeonAtlasEntity(protoId, pos, rot, anchored)));
            }
        }

        if (gridYamlId == null)
            throw new Exception($"Dungeon atlas {path} has no grid");

        foreach (var (parentId, ent) in candidates)
        {
            if (parentId == gridYamlId)
                atlas.Entities.Add(ent);
        }

        return atlas;
    }

    /// <summary>
    /// Mirrors the engine's MapChunkSerializer without creating any chunks.
    /// </summary>
    private static void ReadTiles(DungeonAtlas atlas, MappingDataNode mapGrid, Dictionary<int, int> tileMap)
    {
        if (!mapGrid.TryGet("chunks", out MappingDataNode? chunks))
            return;

        foreach (var (_, chunkNode) in chunks)
        {
            var chunk = (MappingDataNode) chunkNode;
            var ind = chunk.Get<ValueDataNode>("ind").Value.Split(',');
            var origin = new Vector2i(
                int.Parse(ind[0], CultureInfo.InvariantCulture),
                int.Parse(ind[1], CultureInfo.InvariantCulture));

            var size = chunk.TryGet("size", out ValueDataNode? sizeNode) ? sizeNode.AsInt() : 16;
            var version = chunk.TryGet("version", out ValueDataNode? versionNode) ? versionNode.AsInt() : 1;
            var bytes = Convert.FromBase64String(chunk.Get<ValueDataNode>("tiles").Value);

            using var reader = new BinaryReader(new MemoryStream(bytes));

            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var yamlTile = version < 6 ? reader.ReadUInt16() : reader.ReadInt32();
                    var flags = reader.ReadByte();
                    var variant = reader.ReadByte();
                    var rotationMirroring = version >= 7 ? reader.ReadByte() : (byte) 0;

                    var tile = new Tile(tileMap[yamlTile], flags, variant, rotationMirroring);

                    if (tile.IsEmpty)
                        continue;

                    atlas.Tiles[origin * size + new Vector2i(x, y)] = tile;
                }
            }
        }
    }

    private void ReadDecals(DungeonAtlas atlas, MappingDataNode decalChunk)
    {
        if (!decalChunk.TryGet("decals", out MappingDataNode? decals))
            return;

        var read = _serManager.Read<Dictionary<ushort, Decal>, MappingDataNode, DecalChunkDecalsSerializer>(decals, notNullableOverride: true);
        atlas.Decals.AddRange(read.Values);
    }

    /// <summary>
    /// Pre chunk-entity maps keep decals on the grid.
    /// </summary>
    private void ReadLegacyDecals(DungeonAtlas atlas, MappingDataNode decalGrid)
    {
        if (!decalGrid.TryGet("chunkCollection", out MappingDataNode? collection))
            return;

#pragma warning disable CS0618 // Load-only types, which is all we're doing.
        var read = _serManager.Read<DecalGridComponent.DecalGridChunkCollection, MappingDataNode, DecalGridChunkCollectionTypeSerializer>(collection, notNullableOverride: true);
#pragma warning restore CS0618

        foreach (var chunk in read.ChunkCollection.Values)
        {
            atlas.Decals.AddRange(chunk.Decals.Values);
        }
    }
}
