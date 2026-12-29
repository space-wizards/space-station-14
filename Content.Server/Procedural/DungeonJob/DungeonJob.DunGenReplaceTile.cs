using System.Linq;
using System.Threading.Tasks;
using Content.Shared.Procedural;
using Content.Shared.Procedural.DungeonGenerators;
using Robust.Shared.Map;
using Robust.Shared.Random;

namespace Content.Server.Procedural.DungeonJob;

public sealed partial class DungeonJob
{
    /// <summary>
    /// <see cref="ReplaceTileDunGen"/>
    /// </summary>
    private async Task<Dungeon> GenerateTileReplacementDunGen(ReplaceTileDunGen gen, List<Dungeon> dungeons, HashSet<Vector2i> reservedTiles, int seed, IRobustRandom random)
    {
        var replacements = new List<(Vector2i Index, Tile Tile)>();
        var replaced = new HashSet<Vector2i>();
        var noises = GetSeededNoise(gen.Layers.Select(x => x.Noise), seed);

        foreach (var dungeon in dungeons)
        {
            replacements.Clear();

            foreach (var node in dungeon.AllTiles)
            {
                if (reservedTiles.Contains(node))
                    continue;

                for (var layerIndex = 0; layerIndex < gen.Layers.Count; layerIndex++)
                {
                    var layer = gen.Layers[layerIndex];
                    var value = noises[layerIndex].GetNoise(node.X, node.Y);

                    if (value < layer.Threshold)
                        continue;

                    Tile tile;

                    if (random.Prob(gen.VariantWeight))
                    {
                        tile = _tileDefManager.GetVariantTile(_prototype.Index(layer.Tile), random);
                    }
                    else
                    {
                        tile = new Tile(_prototype.Index(layer.Tile).TileId);
                    }

                    replacements.Add((node, tile));
                    replaced.Add(node);
                    break;
                }

                await SuspendDungeon();
            }

            _maps.SetTiles(_gridUid, _grid, replacements);
        }

        return new Dungeon(new List<DungeonRoom>
        {
            new(replaced, _position, Box2i.Empty, new HashSet<Vector2i>()),
        });
    }
}
