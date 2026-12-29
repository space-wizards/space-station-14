using System.Threading.Tasks;
using Content.Shared.Physics;
using Content.Shared.Procedural;
using Content.Shared.Procedural.DungeonLayers;
using Robust.Shared.Collections;
using Robust.Shared.Random;

namespace Content.Server.Procedural.DungeonJob;

public sealed partial class DungeonJob
{
    private async Task PostGen(
        EntityTableDunGen gen,
        List<Dungeon> dungeons,
        HashSet<Vector2i> reservedTiles,
        IRobustRandom random)
    {
        var count = random.Next(gen.MinCount, gen.MaxCount + 1);

        foreach (var dungeon in dungeons)
        {
            var availableRooms = new ValueList<DungeonRoom>();
            availableRooms.AddRange(dungeon.Rooms);
            var availableTiles = new ValueList<Vector2i>(dungeon.AllTiles);

            while (availableTiles.Count > 0 && count > 0)
            {
                var tile = availableTiles.RemoveSwap(random.Next(availableTiles.Count));

                await SuspendDungeon();

                if (!ValidateResume())
                    return;

                if (reservedTiles.Contains(tile) && !gen.IgnoreReserved)
                    continue;

                if (!IsTileFree(tile, (int) CollisionGroup.MachineLayer, (int) CollisionGroup.MachineLayer))
                {
                    continue;
                }

                QueueSpawns(tile, _entTable.GetSpawns(gen.Table, random), stripGhostRoles: true);

                if (_roomFillQueued)
                    await FlushSpawns();

                count--;
            }

            if (gen.PerDungeon)
            {
                count = random.Next(gen.MinCount, gen.MaxCount + 1);
            }
            // Stop if count is 0, otherwise go to next dungeon.
            else if (count == 0)
            {
                return;
            }
        }
    }
}
