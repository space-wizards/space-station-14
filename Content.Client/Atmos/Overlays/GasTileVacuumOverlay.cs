using System.Numerics;
using Content.Client.Graphics;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Atmos.EntitySystems;
using Content.Shared.CCVar;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Color = Robust.Shared.Maths.Color;

namespace Content.Client.Atmos.Overlays;

/// <summary>
/// Overlay responsible for rendering vacuum overlay.
/// </summary>
public sealed partial class GasTileVacuumOverlay : Overlay
{
    /// <summary>
    /// Draw before other overlays so the vacuum shader does not desaturate them.
    /// </summary>
    public const int ContentZIndex = -1;

    public override bool RequestScreenTexture { get; set; } = true;
    private static readonly ProtoId<ShaderPrototype> UnshadedShader = "unshaded";
    private static readonly ProtoId<ShaderPrototype> VacuumOverlayShader = "VacuumDesaturation";
    private static readonly Color EmptyColor = new(0, 0, 0, 0);
    private static readonly Color MarkerColor = new(255f, 0, 0);

    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IConfigurationManager _configManager = default!;

    private readonly SharedMapSystem _maps;
    private readonly SharedTransformSystem _xformSys;
    private readonly EntityQuery<GasTileOverlayComponent> _overlayQuery;
    private readonly ShaderInstance _unshader;
    private readonly ShaderInstance _shader;

    private List<Entity<MapGridComponent>> _intersectingGrids = new();
    private readonly List<GasOverlayChunk> _activeChunks = new();
    private readonly List<(Entity<MapGridComponent> Grid, Matrix3x2 Transform, Box2i LocalBounds, int ChunkStart, int ChunkCount)> _activeGrids = new();
    private readonly OverlayResourceCache<CachedResources> _resources = new();

    // Overlay settings
    private float _intensity; // overlay intensity. 0.0f = turned off, 1.0f = full grayscale

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public GasTileVacuumOverlay()
    {
        IoCManager.InjectDependencies(this);
        ZIndex = ContentZIndex;
        _maps = _entManager.System<SharedMapSystem>();
        _xformSys = _entManager.System<SharedTransformSystem>();
        _overlayQuery = _entManager.GetEntityQuery<GasTileOverlayComponent>();

        _unshader = _proto.Index(UnshadedShader).Instance();
        _shader = _proto.Index(VacuumOverlayShader).InstanceUnique();
        _configManager.OnValueChanged(CCVars.VacuumOverlayIntensity, SetVacuumOverlayIntensity, invokeImmediately: true);
    }

    private void SetVacuumOverlayIntensity(float intensity)
    {
        _intensity = MathHelper.Clamp(intensity, 0f, 1f);
        _shader.SetParameter("intensity", _intensity);
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        if (args.MapId == MapId.Nullspace || _intensity <= 0f)
            return false;

        var mapId = args.MapId;
        var worldAABB = args.WorldAABB;
        var worldBounds = args.WorldBounds;
        var worldToViewportLocal = args.Viewport.GetWorldToLocalMatrix();

        _intersectingGrids.Clear();
        _activeGrids.Clear();
        _activeChunks.Clear();
        _maps.FindGridsIntersecting(mapId, worldAABB, ref _intersectingGrids);

        foreach (var grid in _intersectingGrids)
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
            GasOverlayChunk.CollectVisibleChunks(comp.Chunks, localBounds, GasOverlayChunkFlags.HasVacuum, _activeChunks);
            var chunkCount = _activeChunks.Count - chunkStart;

            if (chunkCount > 0)
                _activeGrids.Add((grid, gridEntToWorld * worldToViewportLocal, localBounds, chunkStart, chunkCount));
        }

        if (_activeGrids.Count == 0)
            return false;

        var res = _resources.GetForViewport(args.Viewport, static _ => new CachedResources());
        var target = args.Viewport.RenderTarget;

        // Probably the resolution of the game window changed, remake the textures.
        if (res.VacuumTarget?.Texture.Size != target.Size)
        {
            res.VacuumTarget?.Dispose();
            res.VacuumTarget = _clyde.CreateRenderTarget(
                target.Size,
                new RenderTargetFormatParameters(RenderTargetColorFormat.Rgba8Srgb),
                name: $"{nameof(GasTileVacuumOverlay)}-blur");
        }

        var worldHandle = args.WorldHandle;
        worldHandle.UseShader(_unshader);

        // If there is no Vacuum after checking all visible tiles, we can bail early
        var anyVacuum = false;

        // We're rendering in the context of the vacuum target texture, which will encode data as to where vacuum effect will be
        worldHandle.RenderInRenderTarget(res.VacuumTarget,
            () =>
            {
                foreach (var (grid, gridEntToViewportLocal, localBounds, chunkStart, chunkCount) in _activeGrids)
                {
                    // Draw commands (like DrawRect) will be using grid coordinates from here
                    worldHandle.SetTransform(gridEntToViewportLocal);

                    // for each tile and its gas --->
                    var chunkEnd = chunkStart + chunkCount;
                    for (var i = chunkStart; i < chunkEnd; i++)
                    {
                        var chunk = _activeChunks[i];
                        var enumerator = new GasChunkEnumerator(chunk);

                        while (enumerator.MoveNext(out var tileGas))
                        {
                            // Check and make sure the tile is within the viewport/screen
                            var tilePosition = chunk.Origin + (enumerator.X, enumerator.Y);
                            if (!localBounds.Contains(tilePosition))
                                continue;

                            if (tileGas.ByteGasTemperature.Value != ThermalByte.StateVacuum)
                                continue;

                            // Encode the strength in the red channel
                            // alpha set to 1 as tile is active
                            worldHandle.DrawRect(Box2.CenteredAround(tilePosition + grid.Comp.TileSizeHalfVector,
                                    grid.Comp.TileSizeVector),
                                MarkerColor);
                            anyVacuum = true;
                        }
                    }
                }
            },
            // This clears the buffer to all zero first...
            EmptyColor);

        // no distortion, no need to render
        if (!anyVacuum)
        {
            worldHandle.UseShader(null);
            worldHandle.SetTransform(Matrix3x2.Identity);
            return false;
        }

        return true;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var res = _resources.GetForViewport(args.Viewport, static _ => new CachedResources());

        if (ScreenTexture is null || res.VacuumTarget is null)
            return;

        _shader.SetParameter("SCREEN_TEXTURE", ScreenTexture);

        args.WorldHandle.UseShader(_shader);
        args.WorldHandle.DrawTextureRect(res.VacuumTarget.Texture, args.WorldBounds);

        args.WorldHandle.UseShader(null);
        args.WorldHandle.SetTransform(Matrix3x2.Identity);
    }

    protected override void DisposeBehavior()
    {
        _resources.Dispose();

        _configManager.UnsubValueChanged(CCVars.VacuumOverlayIntensity, SetVacuumOverlayIntensity);
        base.DisposeBehavior();
    }

    internal sealed class CachedResources : IDisposable
    {
        public IRenderTexture? VacuumTarget;

        public void Dispose()
        {
            VacuumTarget?.Dispose();
        }
    }
}
