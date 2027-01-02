using Content.Client.Atmos.EntitySystems;
using Content.Client.Graphics;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Atmos.EntitySystems;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using System.Numerics;

namespace Content.Client.Atmos.Overlays;

/// <summary>
/// Renders a thermal heatmap overlay for gas tiles, used for equipment like thermal glasses.
/// /// </summary>
public sealed partial class GasTileDangerousTemperatureOverlay : Overlay
{
    public override bool RequestScreenTexture { get; set; } = false;

    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IClyde _clyde = default!;

    private GasTileOverlaySystem? _gasTileOverlay;
    private readonly SharedMapSystem _mapSys;
    private readonly SharedTransformSystem _xformSys;
    private EntityQuery<GasTileOverlayComponent> _overlayQuery;

    private readonly OverlayResourceCache<CachedResources> _resources = new();
    private List<Entity<MapGridComponent>> _grids = new();
    private readonly List<GasOverlayChunk> _activeChunks = new();
    private readonly List<(Entity<MapGridComponent> Grid, Matrix3x2 Transform, Box2i LocalBounds, int ChunkStart, int ChunkCount)> _activeGrids = new();

    // Cache used to transform ThermalByte into Color for overlay
    private readonly Color[] _colorCache = new Color[256];

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowFOV;

    public GasTileDangerousTemperatureOverlay()
    {
        IoCManager.InjectDependencies(this);
        _mapSys = _entManager.System<SharedMapSystem>();
        _xformSys = _entManager.System<SharedTransformSystem>();

        _overlayQuery = _entManager.GetEntityQuery<GasTileOverlayComponent>();

        for (byte i = 0; i <= ThermalByte.TempResolution; i++)
        {
            _colorCache[i] = PreCalculateColor(i);
        }

        _colorCache[ThermalByte.StateVacuum] = Color.Teal;
        _colorCache[ThermalByte.StateVacuum].A = 0.6f;
        _colorCache[ThermalByte.AtmosImpossible] = Color.Transparent;

#if DEBUG // This shouldn't happend so tell me if you see this LimeGreen on the screen
        _colorCache[ThermalByte.ReservedFuture0] = Color.LimeGreen;
        _colorCache[ThermalByte.ReservedFuture1] = Color.LimeGreen;
        _colorCache[ThermalByte.ReservedFuture2] = Color.LimeGreen;
#else
        _colorCache[ThermalByte.ReservedFuture0] = Color.Transparent;
        _colorCache[ThermalByte.ReservedFuture1] = Color.Transparent;
        _colorCache[ThermalByte.ReservedFuture2] = Color.Transparent;
#endif
    }


    /// <summary>
    /// Used for Calculating onscreen color from ThermalByte core value
    /// /// </summary>
    private static Color PreCalculateColor(byte byteTemp)
    {
        // Color Thresholds in Kelvin
        // -150 C
        const float deepFreezeK = 123.15f;
        // -50 C
        const float freezeStartK = 223.15f;
        // 0 C
        const float waterFreezeK = GasOverlayChunk.DangerousTempWaterFreezeK;
        // 50 C
        const float heatStartK = GasOverlayChunk.DangerousTempHeatStartK;
        // 100 C
        const float waterBoilK = 373.15f;
        // 300 C
        const float superHeatK = 573.15f;

        var tempK = byteTemp * ThermalByte.TempDegreeResolution;

        // Neutral Zone Check (0C to 50C)
        // If between 273.15K and 323.15K, it's transparent.
        if (tempK >= waterFreezeK && tempK < heatStartK)
        {
            return Color.Transparent;
        }

        Color resultingColor;

        switch (tempK)
        {
            case < deepFreezeK:
                resultingColor = Color.FromHex("#330066");
                resultingColor.A = 0.7f;
                break;
            case < freezeStartK:
                // Interpolate Deep Purple -> Blue
                // Range: 123.15 to 223.15 (Span: 100)
                resultingColor = Color.InterpolateBetween(
                    Color.FromHex("#330066"),
                    Color.Blue,
                    (tempK - deepFreezeK) * 0.01f);
                resultingColor.A = 0.6f;
                break;
            case < waterFreezeK:
                // Interpolate Blue -> Transparent
                // Range: 223.15 to 273.15 (Span: 50)

                resultingColor = Color.InterpolateBetween(
                    new Color(Color.Blue.R, Color.Blue.G, Color.Blue.B, 0.6f),
                    new Color(Color.Blue.R, Color.Blue.G, Color.Blue.B, 0.2f),
                    (tempK - freezeStartK) * 0.02f);
                break;
            case < waterBoilK:
                // Interpolate Transparent -> Yellow
                // Range: 323.15 to 373.15 (Span: 50)

                resultingColor = Color.InterpolateBetween(
                    new Color(Color.Yellow.R, Color.Yellow.G, Color.Yellow.B, 0.2f),
                    new Color(Color.Yellow.R, Color.Yellow.G, Color.Yellow.B, 0.6f),
                    (tempK - heatStartK) * 0.02f);
                break;
            case < superHeatK:
                // Interpolate Yellow -> Red
                // Range: 373.15 to 573.15 (Span: 200)
                resultingColor = Color.InterpolateBetween(
                    Color.Yellow,
                    Color.Red,
                    (tempK - waterBoilK) * 0.005f);
                resultingColor.A = 0.6f;
                break;
            default:
                resultingColor = Color.DarkRed;
                resultingColor.A = 0.7f;
                break;
        }

        return resultingColor;
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        if (args.MapId == MapId.Nullspace)
            return false;

        _gasTileOverlay ??= _entManager.System<GasTileOverlaySystem>();
        if (_gasTileOverlay == null)
            return false;

        var drawHandle = args.WorldHandle;
        var worldBounds = args.WorldBounds;
        var worldAABB = args.WorldAABB;
        var mapId = args.MapId;
        var worldToViewportLocal = args.Viewport.GetWorldToLocalMatrix();

        _grids.Clear();
        _activeGrids.Clear();
        _activeChunks.Clear();
        _mapSys.FindGridsIntersecting(mapId, worldAABB, ref _grids);

        foreach (var grid in _grids)
        {
            if (!_overlayQuery.TryGetComponent(grid.Owner, out var comp) || comp.Chunks.Count == 0)
                continue;

            var (_, _, gridEntToWorld, worldToGridLocal) = _xformSys.GetWorldPositionRotationMatrixWithInv(grid.Owner);
            var floatBounds = worldToGridLocal.TransformBox(worldBounds).Enlarged(grid.Comp.TileSize);
            var localBounds = new Box2i(
                (int)MathF.Floor(floatBounds.Left),
                (int)MathF.Floor(floatBounds.Bottom),
                (int)MathF.Ceiling(floatBounds.Right),
                (int)MathF.Ceiling(floatBounds.Top));

            var chunkStart = _activeChunks.Count;
            GasOverlayChunk.CollectVisibleChunks(comp.Chunks, localBounds, GasOverlayChunkFlags.HasDangerousTemp, _activeChunks);
            var chunkCount = _activeChunks.Count - chunkStart;

            if (chunkCount > 0)
                _activeGrids.Add((grid, gridEntToWorld * worldToViewportLocal, localBounds, chunkStart, chunkCount));
        }

        if (_activeGrids.Count == 0)
            return false;

        var target = args.Viewport.RenderTarget;
        var res = _resources.GetForViewport(args.Viewport, static _ => new CachedResources());
        if (res.TemperatureTarget is null || res.TemperatureTarget.Texture.Size != target.Size)
        {
            res.TemperatureTarget?.Dispose();
            res.TemperatureTarget = _clyde.CreateRenderTarget(
                target.Size,
                new RenderTargetFormatParameters(RenderTargetColorFormat.Rgba8Srgb),
                name: nameof(GasTileDangerousTemperatureOverlay));
        }

        var anyDrawn = false;

        drawHandle.RenderInRenderTarget(res.TemperatureTarget,
            () =>
            {
                foreach (var (grid, gridEntToViewportLocal, localBounds, chunkStart, chunkCount) in _activeGrids)
                {
                    var gridTileSizeVec = grid.Comp.TileSizeVector;
                    var gridTileCenterVec = grid.Comp.TileSizeHalfVector;

                    drawHandle.SetTransform(gridEntToViewportLocal);

                    var chunkEnd = chunkStart + chunkCount;
                    for (var i = chunkStart; i < chunkEnd; i++)
                    {
                        var chunk = _activeChunks[i];
                        var enumerator = new GasChunkEnumerator(chunk);
                        while (enumerator.MoveNext(out var tileGas))
                        {
                            var tilePosition = chunk.Origin + (enumerator.X, enumerator.Y);
                            if (!localBounds.Contains(tilePosition))
                                continue;

                            var gasColor = _colorCache[tileGas.ByteGasTemperature.Value];

                            if (gasColor.A <= 0f)
                                continue;

                            drawHandle.DrawRect(
                                Box2.CenteredAround(tilePosition + gridTileCenterVec, gridTileSizeVec),
                                gasColor
                            );
                            anyDrawn = true;
                        }
                    }
                }
            },
            new Color(0, 0, 0, 0));

        if (!anyDrawn)
        {
            drawHandle.SetTransform(Matrix3x2.Identity);
            return false;
        }

        return true;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var res = _resources.GetForViewport(args.Viewport, static _ => new CachedResources());

        if (res.TemperatureTarget != null)
            args.WorldHandle.DrawTextureRect(res.TemperatureTarget.Texture, args.WorldBounds);
    }

    protected override void DisposeBehavior()
    {
        _resources.Dispose();
        base.DisposeBehavior();
    }

    private sealed class CachedResources : IDisposable
    {
        public IRenderTexture? TemperatureTarget;

        public void Dispose()
        {
            TemperatureTarget?.Dispose();
        }
    }
}
