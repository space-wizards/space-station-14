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

        foreach (var (cord, mask) in cab_list)
        {
            var spawnPos = new EntityCoordinates(gridUid, cord);
            var effect = SpawnAtPosition(ExtensionLVProtoId, spawnPos);
            if (_spriteQuery.TryComp(effect, out var sprite))
            {
                _sprite.LayerSetRsiState((effect, sprite), 0, $"{ent.Comp.ExtensionStatePrefix}{(int)mask}");
                _sprite.SetColor((effect, sprite), ent.Comp.CableColor);
            }
            ent.Comp.ExtensionCordsEntity.Add(effect);
        }

    }

    public static List<(Vector2, int)> GetPath4Dir(Vector2 start, Vector2 end)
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
        var path = new List<(Vector2, int)> (totalSteps + 1)
        {
            (new Vector2(x + 0.5f, y + 0.5f), 3)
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

            path.Add((new Vector2(x + 0.5f, y + 0.5f), 4));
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
