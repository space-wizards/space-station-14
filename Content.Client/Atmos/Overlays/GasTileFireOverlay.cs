using Content.Client.Atmos.EntitySystems;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Species;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.Enums;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using System.Numerics;

namespace Content.Client.Atmos.Overlays;

/// <summary>
///     Overlay responsible for rendering atmos fire animation.
/// </summary>
public sealed partial class GasTileFireOverlay : Overlay
{
    [Dependency] private IPrototypeManager _protoMan = default!;
    [Dependency] private IResourceCache _resourceCache = default!;
    [Dependency] private IEntityManager _entManager = default!;

    public override OverlaySpace Space => OverlaySpace.WorldSpaceEntities;
    private static readonly ProtoId<ShaderPrototype> UnshadedShader = "unshaded";

    private readonly SharedTransformSystem _xformSys;
    private readonly SharedMapSystem _mapSystem = default!;
    private readonly EntityQuery<TransformComponent> _xformQuery;
    private readonly EntityQuery<GasTileOverlayComponent> _overlayQuery;
    private readonly ShaderInstance _shader;

    private readonly float[] _timer;
    private readonly float[][] _frameDelays;
    private readonly int[] _frameCounter;

    // TODO combine textures into a single texture atlas.
    private readonly Texture[][] _frames;

    private List<Entity<MapGridComponent>> _intersectingGrids = new();
    private readonly List<GasOverlayChunk> _visibleChunks = new();
    private readonly List<Vector2i>[] _fireDrawBatches;

    private const int FireStates = 3;
    private const string FireRsiPath = "/Textures/Effects/fire.rsi";

    public const int GasOverlayZIndex = (int)Shared.DrawDepth.DrawDepth.Effects; // Under ghosts, above mostly everything else

    public GasTileFireOverlay()
    {
        IoCManager.InjectDependencies(this);
        _xformSys = _entManager.System<SharedTransformSystem>();
        _mapSystem = _entManager.System<SharedMapSystem>();
        _xformQuery = _entManager.GetEntityQuery<TransformComponent>();
        _overlayQuery = _entManager.GetEntityQuery<GasTileOverlayComponent>();
        _shader = _protoMan.Index(UnshadedShader).Instance();
        ZIndex = GasOverlayZIndex;

        _timer = new float[FireStates];
        _frameDelays = new float[FireStates][];
        _frameCounter = new int[FireStates];
        _frames = new Texture[FireStates][];
        _fireDrawBatches = new List<Vector2i>[FireStates];

        var fire = _resourceCache.GetResource<RSIResource>(FireRsiPath).RSI;

        for (var i = 0; i < FireStates; i++)
        {
            _fireDrawBatches[i] = new List<Vector2i>();

            if (!fire.TryGetState((i + 1).ToString(), out var state))
                throw new ArgumentOutOfRangeException($"Fire RSI doesn't have state \"{i}\"!");

            _frames[i] = state.GetFrames(RsiDirection.South);
            _frameDelays[i] = state.GetDelays();
            _frameCounter[i] = 0;
        }
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        for (var i = 0; i < FireStates; i++)
        {
            var delays = _frameDelays[i];
            if (delays.Length == 0)
                continue;

            var frameCount = _frameCounter[i];
            _timer[i] += args.DeltaSeconds;
            var time = delays[frameCount];

            if (_timer[i] < time) continue;
            _timer[i] -= time;
            _frameCounter[i] = (frameCount + 1) % _frames[i].Length;
        }
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (args.MapId == MapId.Nullspace)
            return;

        var drawHandle = args.WorldHandle;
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
            GasOverlayChunk.CollectVisibleChunks(comp.Chunks, localBounds, GasOverlayChunkFlags.HasFire, _visibleChunks);
            if (_visibleChunks.Count == 0)
                continue;

            var anyFire = false;
            for (var c = 0; c < _visibleChunks.Count; c++)
            {
                var chunk = _visibleChunks[c];
                var enumerator = new GasChunkEnumerator(chunk);

                while (enumerator.MoveNext(out var gas))
                {
                    if (gas.FireState == 0)
                        continue;

                    var index = chunk.Origin + (enumerator.X, enumerator.Y);
                    if (!localBounds.Contains(index))
                        continue;

                    var fireState = gas.FireState - 1;
                    if ((uint)fireState >= FireStates)
                        continue;

                    _fireDrawBatches[fireState].Add(index);
                    anyFire = true;
                }
            }

            if (!anyFire)
                continue;

            drawHandle.SetTransform(worldMatrix);
            drawHandle.UseShader(_shader);

            for (var i = 0; i < FireStates; i++)
            {
                var batch = _fireDrawBatches[i];
                if (batch.Count == 0)
                    continue;

                var texture = _frames[i][_frameCounter[i]];
                for (var j = 0; j < batch.Count; j++)
                {
                    drawHandle.DrawTexture(texture, batch[j]);
                }

                batch.Clear();
            }
        }
    }
}
