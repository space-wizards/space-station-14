using System.Threading.Tasks;
using Content.Shared.Procedural;
using Content.Shared.Procedural.Components;
using Content.Shared.Procedural.DungeonLayers;
using Robust.Shared.Collections;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server.Procedural.DungeonJob;

public sealed partial class DungeonJob
{
    /// <summary>
    /// <see cref="OreDunGen"/>
    /// </summary>
    /// <remarks>
    /// All dungeons share one pool of tiles, so <see cref="OreDunGen.Count"/> is a total rather than per dungeon.
    /// </remarks>
    private async Task PostGen(
        OreDunGen gen,
        List<Dungeon> dungeons,
        HashSet<Vector2i> reservedTiles,
        IRobustRandom random)
    {
        if (gen.Replacement is not { } replacement)
            return;

        var replaceEntities = new Dictionary<Vector2i, EntityUid>();

        // List is only for picking random seeds, taken tiles get skipped.
        var availableTiles = new HashSet<Vector2i>();
        var availableList = new List<Vector2i>();

        foreach (var dungeon in dungeons)
        {
            foreach (var node in dungeon.AllTiles)
            {
                if (availableTiles.Contains(node) ||
                    reservedTiles.Contains(node) ||
                    !CanReplace(node, replacement, replaceEntities))
                {
                    continue;
                }

                availableTiles.Add(node);
                availableList.Add(node);

                await SuspendDungeon();

                if (!ValidateResume())
                    return;
            }
        }

        var prototype = gen.Entity;

        // TODO: Move this to engine
        if (_prototype.Resolve(gen.Entity, out var proto) &&
            proto.Components.TryGetComponent("EntityRemap", out var comp))
        {
            prototype = ((EntityRemapComponent) comp).Mask.GetValueOrDefault(replacement, gen.Entity);
        }

        var frontier = new ValueList<Vector2i>(32);
        var missing = 0;

        // Iterate the group counts and pathfind out each group.
        for (var i = 0; i < gen.Count; i++)
        {
            await SuspendDungeon();

            if (!ValidateResume())
                return;

            var groupSize = random.Next(gen.MinGroupSize, gen.MaxGroupSize + 1);

            // While we have remaining tiles keep iterating
            while (groupSize > 0 && availableTiles.Count > 0)
            {
                frontier.Clear();
                frontier.Add(PickAvailable(availableList, availableTiles, random));

                // This essentially may lead to a vein being split in multiple areas but the count matters more than position.
                while (frontier.Count > 0 && groupSize > 0)
                {
                    // Need to pick a random index so we don't just get straight lines of ores.
                    var frontierIndex = random.Next(frontier.Count);
                    var node = frontier[frontierIndex];
                    frontier.RemoveSwap(frontierIndex);
                    availableTiles.Remove(node);

                    // Add neighbors if they're valid, worst case we add no more and pick another random seed tile.
                    for (var x = -1; x <= 1; x++)
                    {
                        for (var y = -1; y <= 1; y++)
                        {
                            var neighbor = new Vector2i(node.X + x, node.Y + y);

                            if (frontier.Contains(neighbor) || !availableTiles.Contains(neighbor))
                                continue;

                            frontier.Add(neighbor);
                        }
                    }

                    _entManager.DeleteEntity(replaceEntities[node]);
                    _entManager.SpawnAtPosition(prototype, _maps.GridTileToLocal(_gridUid, _grid, node));
                    groupSize--;
                }
            }

            missing += groupSize;
        }

        if (missing > 0)
            _sawmill.Warning($"Ran out of {replacement} for {gen.Entity} veins, {missing} short");
    }

    /// <summary>
    /// Whether the tile has the replacement entity on it.
    /// </summary>
    private bool CanReplace(Vector2i node, EntProtoId replacement, Dictionary<Vector2i, EntityUid> replaceEntities)
    {
        if (!_maps.TryGetTile(_grid, node, out var tile) || tile.IsEmpty)
            return false;

        var enumerator = _maps.GetAnchoredEntities(_gridUid, _grid, node);

        while (enumerator.MoveNext(out var uid))
        {
            if (_entManager.GetComponent<MetaDataComponent>(uid.Value).EntityPrototype?.ID != replacement.Id)
                continue;

            replaceEntities[node] = uid.Value;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Picks and removes a random tile that's still available.
    /// </summary>
    private static Vector2i PickAvailable(List<Vector2i> list, HashSet<Vector2i> available, IRobustRandom random)
    {
        while (true)
        {
            var index = random.Next(list.Count);
            var node = list[index];
            list.RemoveSwap(index);

            if (available.Remove(node))
                return node;
        }
    }
}
