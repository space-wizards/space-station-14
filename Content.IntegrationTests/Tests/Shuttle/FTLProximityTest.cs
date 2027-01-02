using System.Collections.Generic;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server.Shuttles.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Random;

namespace Content.IntegrationTests.Tests.Shuttle;

[TestOf(typeof(ShuttleSystem))]
public sealed class FTLProximityTest : GameTest
{
    private const int Attempts = 500;

    /// <summary>
    /// Arrives next to a point in space near the station similar to VGRoid.
    /// </summary>
    [Test]
    public async Task ArriveNearPoint([Values] bool debris)
    {
        await AssertNoOverlaps(debris, (station, random) =>
        {
            var aabb = station.Comp.LocalAABB;
            var padding = MathF.Max(aabb.Width, aabb.Height);
            return new EntityCoordinates(station, aabb.Center + random.NextVector2(padding + 300f, padding + 350f));
        });
    }

    /// <summary>
    /// Arrives next to the station itself similar to shuttles and the trade station.
    /// </summary>
    [Test]
    public async Task ArriveNearGrid([Values] bool debris)
    {
        await AssertNoOverlaps(debris, (station, _) => new EntityCoordinates(station, Vector2.Zero));
    }

    private async Task AssertNoOverlaps(
        bool spawnDebris,
        Func<Entity<MapGridComponent>, IRobustRandom, EntityCoordinates> getTarget)
    {
        var stationMap = await Pair.CreateTestMap();
        var otherMap = await Pair.CreateTestMap();
        var mapSystem = Server.System<SharedMapSystem>();
        var shuttleSystem = Server.System<ShuttleSystem>();
        var xformSystem = Server.System<SharedTransformSystem>();
        var random = Server.ResolveDependency<IRobustRandom>();

        await Server.WaitAssertion(() =>
        {
            var station = stationMap.Grid;
            var arriving = otherMap.Grid;

            // Neither grid is centered on its origin and the arriving one is about as large as a VGRoid.
            FillTiles(station, new Box2i(-90, -30, 70, 60));
            FillTiles(arriving, new Box2i(-90, -110, 170, 150));

            // Wrecks around the station.
            if (spawnDebris)
            {
                for (var i = 0; i < 16; i++)
                {
                    var debris = mapSystem.CreateGridEntity(stationMap.MapId);
                    var angle = Angle.FromDegrees(i * 360 / 16f);
                    xformSystem.SetWorldPosition(debris, angle.RotateVec(new Vector2(320f + i % 4 * 60f, 0f)));
                    FillTiles(debris, new Box2i(-8, -8, 8, 8));
                }
            }

            var overlaps = new List<string>();
            var grids = new List<Entity<MapGridComponent>>();

            for (var seed = 0; seed < Attempts; seed++)
            {
                random.SetSeed(seed);
                xformSystem.SetCoordinates(arriving, new EntityCoordinates(otherMap.MapUid, Vector2.Zero));

                Assert.That(shuttleSystem.TryFTLProximity(arriving.Owner, getTarget(station, random)));

                var (position, rotation) = xformSystem.GetWorldPositionRotation(arriving);
                var bounds = new Box2Rotated(arriving.Comp.LocalAABB.Translated(position), rotation, position);

                grids.Clear();
                mapSystem.FindGridsIntersecting(stationMap.MapId, bounds, ref grids);

                if (grids.Exists(grid => grid.Owner != arriving.Owner))
                    overlaps.Add($"seed {seed}: {position}, {rotation}");
            }

            Assert.That(overlaps, Is.Empty, $"{overlaps.Count} of {Attempts} arrivals overlapped another grid");
        });

        return;

        void FillTiles(Entity<MapGridComponent> grid, Box2i box)
        {
            var tiles = new List<(Vector2i, Tile)>();

            for (var x = box.Left; x < box.Right; x++)
            {
                for (var y = box.Bottom; y < box.Top; y++)
                {
                    tiles.Add((new Vector2i(x, y), new Tile(1)));
                }
            }

            mapSystem.SetTiles(grid, tiles);
        }
    }
}
