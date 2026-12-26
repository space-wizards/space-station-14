using Content.Client.Atmos.Components;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Atmos.EntitySystems;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.Enums;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;
using Robust.Shared.Utility;
using System.Numerics;
using DrawDepth = Content.Shared.DrawDepth.DrawDepth;

namespace Content.Client.Atmos.Overlays;

/// <summary>
/// Overlay responsible for rendering visible atmos gasses (like plasma for example) usin.
/// </summary>
public sealed partial class GasTileVisibleGasOverlay : Overlay
{
    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IResourceCache _resourceCache = default!;

    private readonly SharedAtmosphereSystem _atmosphereSystem;
    private readonly SharedMapSystem _mapSystem;
    private readonly SharedTransformSystem _xformSys;
    private readonly SharedGasTileOverlaySystem _gasTileOverlaySystem;
    private readonly SpriteSystem _spriteSystem;
    private readonly EntityQuery<TransformComponent> _xformQuery;
    private readonly EntityQuery<GasTileOverlayComponent> _overlayQuery;

    public override OverlaySpace Space => OverlaySpace.WorldSpaceEntities | OverlaySpace.WorldSpaceBelowWorld;

    // Gas overlays
    private readonly float[] _timer;
    private readonly float[][] _frameDelays;
    private readonly int[] _frameCounter;

    // TODO combine textures into a single texture atlas.
    private readonly Texture[][] _frames;

    private readonly int _gasCount;
    private List<Entity<MapGridComponent>> _intersectingGrids = new();
    private readonly List<GasOverlayChunk> _visibleChunks = new();
    private readonly List<(Vector2i Pos, byte Opacity)>[] _gasDrawBatches;

    public const int GasOverlayZIndex = (int)DrawDepth.Gasses; // Under ghosts and fire, above mostly everything else

    public GasTileVisibleGasOverlay()
    {
        IoCManager.InjectDependencies(this);
        _atmosphereSystem = _entManager.System<SharedAtmosphereSystem>();
        _mapSystem = _entManager.System<SharedMapSystem>();
        _xformSys = _entManager.System<SharedTransformSystem>();
        _gasTileOverlaySystem = _entManager.System<SharedGasTileOverlaySystem>();
        _spriteSystem = _entManager.System<SpriteSystem>();
        _xformQuery = _entManager.GetEntityQuery<TransformComponent>();
        _overlayQuery = _entManager.GetEntityQuery<GasTileOverlayComponent>();

        ZIndex = GasOverlayZIndex;

        _gasCount = _gasTileOverlaySystem.VisibleGasId.Length;
        _timer = new float[_gasCount];
        _frameDelays = new float[_gasCount][];
        _frameCounter = new int[_gasCount];
        _frames = new Texture[_gasCount][];
        _gasDrawBatches = new List<(Vector2i Pos, byte Opacity)>[_gasCount];

        for (var i = 0; i < _gasCount; i++)
        {
            _gasDrawBatches[i] = new List<(Vector2i Pos, byte Opacity)>();
            var gasPrototype = _atmosphereSystem.GetGas(_gasTileOverlaySystem.VisibleGasId[i]);

            switch (gasPrototype.GasOverlaySprite)
            {
                case SpriteSpecifier.Rsi animated:
                    var rsi = _resourceCache.GetResource<RSIResource>(animated.RsiPath).RSI;
                    var stateId = animated.RsiState;

                    if (!rsi.TryGetState(stateId, out var state))
                        continue;

                    _frames[i] = state.GetFrames(RsiDirection.South);
                    _frameDelays[i] = state.GetDelays();
                    _frameCounter[i] = 0;
                    break;
                case SpriteSpecifier.Texture texture:
                    _frames[i] = new[] { _spriteSystem.Frame0(texture) };
                    _frameDelays[i] = Array.Empty<float>();
                    break;
            }
        }
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        for (var i = 0; i < _gasCount; i++)
        {
            var delays = _frameDelays[i];
            if (delays.Length == 0)
                continue;

            var frameCount = _frameCounter[i];
            _timer[i] += args.DeltaSeconds;
            var time = delays[frameCount];

            if (_timer[i] < time)
                continue;

            _timer[i] -= time;
            _frameCounter[i] = (frameCount + 1) % _frames[i].Length;
        }
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (args.MapId == MapId.Nullspace)
            return;

        var drawHandle = args.WorldHandle;
        var mapUid = _mapSystem.GetMapOrInvalid(args.MapId);

        if (_entManager.TryGetComponent<MapAtmosphereComponent>(mapUid, out var atmos))
            DrawMapOverlay(drawHandle, args, mapUid, atmos);

        if (args.Space != OverlaySpace.WorldSpaceEntities)
            return;

        _intersectingGrids.Clear();
        _mapSystem.FindGridsIntersecting(args.MapId, args.WorldAABB, ref _intersectingGrids);

        foreach (var grid in _intersectingGrids)
        {
            if (!_overlayQuery.TryGetComponent(grid.Owner, out var comp) ||
                comp.Chunks.Count == 0 ||
                !_xformQuery.TryGetComponent(grid.Owner, out var gridXform))
            {
                continue;
            }

            var (_, _, worldMatrix, invMatrix) = _xformSys.GetWorldPositionRotationMatrixWithInv(gridXform);
            var floatBounds = invMatrix.TransformBox(args.WorldBounds).Enlarged(grid.Comp.TileSize);
            var localBounds = new Box2i(
                (int)MathF.Floor(floatBounds.Left),
                (int)MathF.Floor(floatBounds.Bottom),
                (int)MathF.Ceiling(floatBounds.Right),
                (int)MathF.Ceiling(floatBounds.Top));

            _visibleChunks.Clear();
            GasOverlayChunk.CollectVisibleChunks(comp.Chunks, localBounds, GasOverlayChunkFlags.HasVisibleGas, _visibleChunks);
            if (_visibleChunks.Count == 0)
                continue;

            var anyGas = false;
            for (var c = 0; c < _visibleChunks.Count; c++)
            {
                var chunk = _visibleChunks[c];
                var enumerator = new GasChunkEnumerator(chunk);

                while (enumerator.MoveNext(out var gas))
                {
                    var opacities = gas.Opacity;
                    if (opacities == null)
                        continue;

                    var tilePosition = chunk.Origin + (enumerator.X, enumerator.Y);
                    if (!localBounds.Contains(tilePosition))
                        continue;

                    var count = Math.Min(_gasCount, opacities.Length);
                    for (var i = 0; i < count; i++)
                    {
                        var opacity = opacities[i];
                        if (opacity > 0)
                        {
                            _gasDrawBatches[i].Add((tilePosition, opacity));
                            anyGas = true;
                        }
                    }
                }
            }

            if (!anyGas)
                continue;

            drawHandle.SetTransform(worldMatrix);
            drawHandle.UseShader(null);

            for (var i = 0; i < _gasCount; i++)
            {
                var batch = _gasDrawBatches[i];
                if (batch.Count == 0)
                    continue;

                var frames = _frames[i];
                if (frames != null)
                {
                    var texture = frames[_frameCounter[i]];
                    for (var j = 0; j < batch.Count; j++)
                    {
                        var (pos, opacity) = batch[j];
                        drawHandle.DrawTexture(texture, pos, Color.White.WithAlpha(opacity));
                    }
                }

                batch.Clear();
            }
        }
    }

    private void DrawMapOverlay(
        DrawingHandleWorld handle,
        OverlayDrawArgs args,
        EntityUid map,
        MapAtmosphereComponent atmos)
    {
        var mapGrid = _entManager.HasComponent<MapGridComponent>(map);

        // map-grid atmospheres get drawn above grids
        if (mapGrid && args.Space != OverlaySpace.WorldSpaceEntities)
            return;

        // Normal map atmospheres get drawn below grids
        if (!mapGrid && args.Space != OverlaySpace.WorldSpaceBelowWorld)
            return;

        var opacities = atmos.OverlayData.Opacity;
        if (opacities == null)
            return;

        var bottomLeft = args.WorldAABB.BottomLeft.Floored();
        var topRight = args.WorldAABB.TopRight.Ceiled();
        var count = Math.Min(_gasCount, opacities.Length);

        for (var i = 0; i < count; i++)
        {
            var opacity = opacities[i];
            if (opacity == 0)
                continue;

            var frames = _frames[i];
            if (frames == null)
                continue;

            var texture = frames[_frameCounter[i]];
            var color = Color.White.WithAlpha(opacity);

            for (var x = bottomLeft.X; x <= topRight.X; x++)
            {
                for (var y = bottomLeft.Y; y <= topRight.Y; y++)
                {
                    handle.DrawTexture(texture, new Vector2(x, y), color);
                }
            }
        }
    }
}
