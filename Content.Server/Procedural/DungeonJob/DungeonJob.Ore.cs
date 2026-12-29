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
    private async Task PostGen(
        OreDunGen gen,
        List<Dungeon> dungeons,
        HashSet<Vector2i> reservedTiles,
        IRobustRandom random)
    {
        if (gen.Replacement is not { } replacement)
            return;

        foreach (var dungeon in dungeons)
        {
            var emptyTiles = false;
            var replaceEntities = new Dictionary<Vector2i, EntityUid>();

            // List is only for picking random seeds, taken tiles get skipped.
            var availableTiles = new HashSet<Vector2i>();
            var availableList = new List<Vector2i>();

            foreach (var node in dungeon.AllTiles)
            {
                if (reservedTiles.Contains(node))
                    continue;

                // Empty tile, skip if relevant.
                if (!emptyTiles && (!_maps.TryGetTile(_grid, node, out var tile) || tile.IsEmpty))
                    continue;

                // Check if it's a valid spawn, if so then use it.
                var enumerator = _maps.GetAnchoredEntities(_gridUid, _grid, node);
                var found = IsQueued(node, replacement);

                // We use existing entities as a mark to spawn in place
                // OR
                // We check for any existing entities to see if we can spawn there.
                while (!found && enumerator.MoveNext(out var uid))
                {
                    var prototype = _entManager.GetComponent<MetaDataComponent>(uid.Value).EntityPrototype;

                    if (prototype?.ID == replacement.Id)
                    {
                        replaceEntities[node] = uid.Value;
                        found = true;
                    }
                }

                if (!found)
                    continue;

                // Add it to valid nodes.
                availableTiles.Add(node);
                availableList.Add(node);

                await SuspendDungeon();

                if (!ValidateResume())
                    return;
            }

            var remapping = new Dictionary<EntProtoId, EntProtoId>();

            // TODO: Move this to engine
            if (_prototype.Resolve(gen.Entity, out var proto) &&
                proto.Components.TryGetComponent("EntityRemap", out var comps))
            {
                var remappingComp = (EntityRemapComponent)comps;
                remapping = remappingComp.Mask;
            }

            var frontier = new ValueList<Vector2i>(32);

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
                    var startNode = PickAvailable(availableList, availableTiles, random);
                    frontier.Clear();
                    frontier.Add(startNode);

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

                        var prototype = remapping.GetValueOrDefault(replacement, gen.Entity);

                        // Tile valid salad so add it.
                        if (!TryReplaceQueued(node, replacement, prototype))
                        {
                            if (replaceEntities.Remove(node, out var existingEnt))
                                _entManager.DeleteEntity(existingEnt);

                            QueueSpawn(node, prototype);
                        }

                        groupSize--;
                    }
                }

                if (groupSize > 0)
                {
                    _sawmill.Warning($"Found remaining group size for ore veins of {replacement}!");
                }
            }
        }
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
