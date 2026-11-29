using Content.Client.SubFloor;
using Content.Shared.Power.Components;
using Robust.Client.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using System.Numerics;
using static Content.Shared.Fax.AdminFaxEuiMsg;

namespace Content.Client.Power.VisibleCableExtension;

//TODO it's a bad aproach to make this clientside
// just make it shared, PVS is hell

/// <summary>
/// Spawns a client-side visual line between an <see cref="ExtensionCableReceiverComponent"/>
/// and its connected <see cref="ExtensionCableReceiverComponent.Provider"/>.
/// </summary>
public sealed partial class VisibleCableExtensionSystem : EntitySystem
{
    private static readonly EntProtoId ExtensionLVProtoId = "VisibleCableExtensionLV";

    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private EntityQuery<TransformComponent> _xformQuery = default!;
    [Dependency] private EntityQuery<SpriteComponent> _spriteQuery = default!;

    [SubscribeLocalEvent]
    private void OnAfterAutoHandleState(Entity<ExtensionCableReceiverComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateCable(ent);
    }

    [SubscribeLocalEvent]
    private void OnAnchorStateChangedEvent(Entity<ExtensionCableReceiverComponent> ent, ref AnchorStateChangedEvent args)
    {
        UpdateCable(ent);
    }
    private static readonly float LvCableOffset = 0.22f;

    /// <summary>
    /// Spawns and stretches <see cref="ExtensionLVProtoId"/> between the power receiver and its provider.
    /// </summary>
    private void UpdateCable(Entity<ExtensionCableReceiverComponent> ent)
    {
        foreach (var cord in ent.Comp.ExtensionCordsEntity)
            QueueDel(cord);
        ent.Comp.ExtensionCordsEntity.Clear();

        if (ent.Comp.Provider is not { } providerUid || TerminatingOrDeleted(providerUid))
            return;

        if (!_xformQuery.TryComp(ent, out var receiverXform) ||
            !_xformQuery.TryComp(providerUid, out var providerXform))
            return;

        if (receiverXform.GridUid is not { } gridUid || gridUid != providerXform.GridUid)
            return;

        if (!receiverXform.Anchored)
            return;

        var diff = receiverXform.LocalPosition - providerXform.LocalPosition;
        var angle = diff.ToAngle();
        var distance = diff.Length();
        if (distance <= 0.001f)
            return;

        var cab_list = GetPath4Dir(receiverXform.LocalPosition, providerXform.LocalPosition);

        for (int i = 0; i < cab_list.Count; i++)
        {
            var spawnPos = new EntityCoordinates(gridUid, cab_list[i]);
            var effect = SpawnAtPosition(ExtensionLVProtoId, spawnPos);
            if (_spriteQuery.TryComp(effect, out var sprite))
            {
                var mask = CalculateMask(i, cab_list);
                if (mask == PathSegment.None)
                    continue;

                _sprite.LayerSetRsiState((effect, sprite), 0, $"{ent.Comp.ExtensionStatePrefix}{(int)mask}");
                _sprite.SetColor((effect, sprite), ent.Comp.CableColor);
            }
            ent.Comp.ExtensionCordsEntity.Add(effect);
        }

    }

    private PathSegment CalculateMask(int v, List<Vector2> cab_list)
    {
        if (cab_list.Count < 2)
            return PathSegment.None;

        // Start tile: direction toward the next tile
        if (v == 0)
            return GetEndMask(cab_list[1] - cab_list[0]);

        // End tile: direction back toward the previous tile
        if (v == cab_list.Count - 1)
            return GetEndMask(cab_list[v - 1] - cab_list[v]);

        // Middle tiles: vectors from current tile to both neighbors
        var toPrev = cab_list[v - 1] - cab_list[v];
        var toNext = cab_list[v + 1] - cab_list[v];

        // Straight segments
        if (toPrev.Y == 0 && toNext.Y == 0)
            return PathSegment.Horizontal;

        if (toPrev.X == 0 && toNext.X == 0)
            return PathSegment.Vertical;

        // Bends: combine both neighbor directions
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

    public static List<Vector2> GetPath4Dir(Vector2 start, Vector2 end)
    {
        int x = (int)(start.X - 0.5f);
        int y = (int)(start.Y - 0.5f);
        int endX = (int)(end.X - 0.5f);
        int endY = (int)(end.Y - 0.5f);

        int dx = Math.Abs(endX - x);
        int dy = Math.Abs(endY - y);
        int stepX = Math.Sign(endX - x);
        int stepY = Math.Sign(endY - y);

        int totalSteps = dx + dy;
        var path = new List<Vector2>(totalSteps + 1)
        {
            new Vector2(x + 0.5f, y + 0.5f)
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

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<ExtensionCableReceiverComponent> ent, ref ComponentShutdown args)
    {
        foreach (var cord in ent.Comp.ExtensionCordsEntity)
            QueueDel(cord);
        ent.Comp.ExtensionCordsEntity.Clear();
    }
}
