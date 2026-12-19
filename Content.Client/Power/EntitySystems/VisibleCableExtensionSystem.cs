using Content.Shared.Power.Components;
using Robust.Client.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using System.Numerics;

namespace Content.Client.Power.EntitySystems.VisibleCableExtension;

/// <summary>
/// Spawns a client-side only extension cable between an <see cref="ExtensionCableReceiverComponent"/>
/// and its connected <see cref="ExtensionCableReceiverComponent.Provider"/>.
/// </summary>
public sealed partial class VisibleCableExtensionSystem : EntitySystem
{
    private static readonly EntProtoId ExtensionLVProtoId = "VisibleCableExtensionLV";

    [Dependency] private SpriteSystem _sprite = default!;

    [Dependency] private EntityQuery<SpriteComponent> _spriteQuery = default!;

    [SubscribeLocalEvent]
    private void OnAfterAutoHandleState(Entity<ExtensionCableReceiverComponent> ent, ref AfterAutoHandleStateEvent args) => UpdateCable(ent);

    [SubscribeLocalEvent]
    private void OnAnchorStateChangedEvent(Entity<ExtensionCableReceiverComponent> ent, ref AnchorStateChangedEvent args) => UpdateCable(ent);

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<ExtensionCableReceiverComponent> ent, ref ComponentShutdown args) => DeleteOldExtensionCables(ent);

    /// <summary>
    /// Spawns <see cref="ExtensionLVProtoId"/> between the power receiver and its provider.
    /// </summary>
    private void UpdateCable(Entity<ExtensionCableReceiverComponent> ent)
    {
        DeleteOldExtensionCables(ent);

        var xform = Transform(ent);

        if (xform == null || xform.GridUid is not { } gridUid || !xform.Anchored)
            return;

        if (ent.Comp.ProviderOffset.Length() <= 0.001f)
            return;

        var cableList = GetPath4Dir(xform.LocalPosition, ent.Comp.ProviderOffset);

        for (var i = 0; i < cableList.Count; i++)
        {
            var mask = CalculateMask(i, cableList);
            if (mask == PathSegment.None)
                continue;

            var spawnPos = new EntityCoordinates(gridUid, cableList[i]);
            var effect = SpawnAtPosition(ExtensionLVProtoId, spawnPos);
            if (_spriteQuery.TryComp(effect, out var sprite))
            {
                _sprite.LayerSetRsiState((effect, sprite), 0, $"{ent.Comp.ExtensionStatePrefix}{(int)mask}");
            }
            ent.Comp.ExtensionCordsEntity.Add(effect);
        }
    }

    private PathSegment CalculateMask(int index, List<Vector2> cableList)
    {
        if (cableList.Count < 2)
            return PathSegment.None;

        // Start tile: direction toward the next tile
        if (index == 0)
            return GetEndMask(cableList[1] - cableList[0]);

        // End tile: direction back toward the previous tile
        if (index == cableList.Count - 1)
            return GetEndMask(cableList[index - 1] - cableList[index]);

        // Middle tiles: vectors from current tile to both neighbors
        var toPrev = cableList[index - 1] - cableList[index];
        var toNext = cableList[index + 1] - cableList[index];

        // Straight segments
        if (toPrev.Y == 0 && toNext.Y == 0)
            return PathSegment.Horizontal;

        if (toPrev.X == 0 && toNext.X == 0)
            return PathSegment.Vertical;

        // Bend corner cable segments
        var combined = toPrev + toNext;

        if (combined.X > 0 && combined.Y > 0) return PathSegment.BendUpRight;
        if (combined.X < 0 && combined.Y > 0) return PathSegment.BendUpLeft;
        if (combined.X > 0 && combined.Y < 0) return PathSegment.BendDownRight;
        if (combined.X < 0 && combined.Y < 0) return PathSegment.BendDownLeft;

        return PathSegment.None;
    }

    private static PathSegment GetEndMask(Vector2 dir)
    {
        if (dir.Y > 0) return PathSegment.StartUp;
        if (dir.Y < 0) return PathSegment.StartDown;
        if (dir.X < 0) return PathSegment.StartLeft;
        if (dir.X > 0) return PathSegment.StartRight;

        return PathSegment.None;
    }

    /// <summary>
    /// calculates a list of tile positions between a start and end.
    /// Start is LocalPosition of the receiver, end is the relative offset from receiver to provider.
    /// </summary>
    public static List<Vector2> GetPath4Dir(Vector2 start, Vector2 relativeEnd)
    {
        int x = (int)MathF.Floor(start.X);
        int y = (int)MathF.Floor(start.Y);

        int deltaX = (int)MathF.Round(relativeEnd.X);
        int deltaY = (int)MathF.Round(relativeEnd.Y);

        int dx = Math.Abs(deltaX);
        int dy = Math.Abs(deltaY);
        int stepX = Math.Sign(deltaX);
        int stepY = Math.Sign(deltaY);

        int totalSteps = dx + dy;
        var path = new List<Vector2>(totalSteps + 1)
        {
            start
        };

        int ix = 0;
        int iy = 0;

        for (int i = 0; i < totalSteps; i++)
        {
            if ((2 * ix + 1) * dy < (2 * iy + 1) * dx)
            {
                x += stepX;
                ix++;
            }
            else
            {
                y += stepY;
                iy++;
            }

            path.Add(new Vector2(x + 0.5f, y + 0.5f));
        }

        return path;
    }

    private void DeleteOldExtensionCables(Entity<ExtensionCableReceiverComponent> ent)
    {
        foreach (var cord in ent.Comp.ExtensionCordsEntity)
            QueueDel(cord);
        ent.Comp.ExtensionCordsEntity.Clear();
    }
}
