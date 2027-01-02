using System.Threading.Tasks;
using Content.Shared.Procedural;
using Content.Shared.Procedural.PostGeneration;
using Robust.Shared.Random;

namespace Content.Server.Procedural.DungeonJob;

public sealed partial class DungeonJob
{
    /// <summary>
    /// <see cref="CorridorClutterDunGen"/>
    /// </summary>
    private async Task PostGen(CorridorClutterDunGen gen, Dungeon dungeon, HashSet<Vector2i> reservedTiles, IRobustRandom random)
    {
        var count = (int)Math.Ceiling(dungeon.CorridorTiles.Count * gen.Chance);
        var contents = _prototype.Index(gen.Contents);

        // Every corridor tile could be blocked so don't spin forever.
        var attempts = dungeon.CorridorTiles.Count * 4;

        while (count > 0 && attempts-- > 0)
        {
            var tile = random.Pick(dungeon.CorridorTiles);

            if (HasHardAnchored(tile))
                continue;

            count--;

            if (reservedTiles.Contains(tile))
                continue;

            QueueSpawns(tile, _entTable.GetSpawns(contents, random));
            await SuspendIfOutOfTime();

            if (!ValidateResume())
                return;
        }
    }
}
