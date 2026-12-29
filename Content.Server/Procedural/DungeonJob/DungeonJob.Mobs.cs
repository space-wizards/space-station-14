using System.Threading.Tasks;
using Content.Shared.Physics;
using Content.Shared.Procedural;
using Content.Shared.Procedural.DungeonLayers;
using Robust.Shared.Collections;
using Robust.Shared.Random;

namespace Content.Server.Procedural.DungeonJob;

public sealed partial class DungeonJob
{
    /// <summary>
    /// <see cref="MobsDunGen"/>
    /// </summary>
    private async Task PostGen(
        MobsDunGen gen,
        Dungeon dungeon,
        IRobustRandom random)
    {
        var availableRooms = new ValueList<DungeonRoom>();
        availableRooms.AddRange(dungeon.Rooms);
        var availableTiles = new ValueList<Vector2i>(dungeon.AllTiles);
        var contents = _prototype.Index(gen.Contents);

        var count = random.Next(gen.MinCount, gen.MaxCount + 1);

        for (var i = 0; i < count; i++)
        {
            while (availableTiles.Count > 0)
            {
                var tile = availableTiles.RemoveSwap(random.Next(availableTiles.Count));

                if (!IsTileFree(tile, (int) CollisionGroup.MachineLayer, (int) CollisionGroup.MachineLayer))
                {
                    continue;
                }

                QueueSpawns(tile, _entTable.GetSpawns(contents, random), stripGhostRoles: true);

                break;
            }

            await SuspendDungeon();

            if (!ValidateResume())
                return;
        }
    }
}
